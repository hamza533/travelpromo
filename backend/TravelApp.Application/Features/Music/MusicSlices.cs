using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Domain.Media;

namespace TravelApp.Application.Features.Music;

/// <summary>An agency's own soundtrack. <see cref="Url"/> is for listening in the app.</summary>
public sealed record MusicTrackDto(Guid Id, string Title, MusicMood Mood, string Url, long SizeBytes, DateTimeOffset CreatedAt);

internal static class MusicTrackReader
{
    public static async Task<IReadOnlyList<MusicTrackDto>> ToDtosAsync(
        IApplicationDbContext db, IMediaStorage storage, IReadOnlyList<MusicTrack> tracks, CancellationToken cancellationToken)
    {
        var fileIds = tracks.Select(t => t.FileId).ToList();
        var files = await db.MediaFiles.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);
        return [.. tracks.Where(t => files.ContainsKey(t.FileId)).Select(t =>
            new MusicTrackDto(t.Id, t.Title, t.Mood, storage.GetAppUrl(files[t.FileId].RelativePath), files[t.FileId].SizeBytes, t.CreatedAt))];
    }
}

public sealed record ListMusicQuery : IRequest<IReadOnlyList<MusicTrackDto>>;

internal sealed class ListMusicHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage)
    : IRequestHandler<ListMusicQuery, IReadOnlyList<MusicTrackDto>>
{
    public async Task<IReadOnlyList<MusicTrackDto>> Handle(ListMusicQuery request, CancellationToken cancellationToken)
    {
        var tracks = await db.MusicTracks.AsNoTracking()
            .Where(t => t.AgencyId == currentUser.AgencyId)
            .OrderByDescending(t => t.CreatedAt).Take(200)
            .ToListAsync(cancellationToken);
        return await MusicTrackReader.ToDtosAsync(db, storage, tracks, cancellationToken);
    }
}

/// <summary>Stores an MP3 or M4A track (≤ 15 MB). No processing: the renderer plays it as is.</summary>
public sealed record UploadMusicCommand(Stream Content, long Length, string FileName, string? Title, MusicMood? Mood) : IRequest<MusicTrackDto>;

internal sealed class UploadMusicHandler(
    IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, StorageQuota quota, TimeProvider time)
    : IRequestHandler<UploadMusicCommand, MusicTrackDto>
{
    public const long MaxBytes = 15L * 1024 * 1024;

    public async Task<MusicTrackDto> Handle(UploadMusicCommand request, CancellationToken cancellationToken)
    {
        if (request.Length <= 0) throw Invalid("file", "Choose a music file.");
        if (request.Length > MaxBytes) throw Invalid("file", "Music files can be up to 15 MB.");
        if (!request.Content.CanSeek) throw new InvalidOperationException("Upload streams must be seekable to sniff their type.");

        var header = new byte[16];
        var read = await request.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        request.Content.Position = 0;
        var (contentType, extension) = Sniff(header.AsSpan(0, read)) ?? throw Invalid("file", "Use an MP3 or M4A music file.");

        var title = string.IsNullOrWhiteSpace(request.Title) ? Path.GetFileNameWithoutExtension(request.FileName) : request.Title;
        if (string.IsNullOrWhiteSpace(title)) title = "My track";
        if (title.Length > MusicTrack.MaxTitleLength) title = title[..MusicTrack.MaxTitleLength];
        var mood = request.Mood is { } m && Enum.IsDefined(m) ? m : MusicMood.Upbeat;

        var agencyId = currentUser.AgencyId;
        await quota.EnsureCanStoreAsync(agencyId, request.Length, cancellationToken);
        var stored = await storage.SaveAsync(agencyId, MediaKind.Music, request.Content, extension, cancellationToken);
        var now = time.GetUtcNow();
        MusicTrack track;
        try
        {
            var file = MediaFile.Create(agencyId, MediaKind.Music, stored.RelativePath, contentType, stored.SizeBytes, null, null, now);
            track = MusicTrack.Create(agencyId, title, mood, file.Id, now);
            db.MediaFiles.Add(file);
            db.MusicTracks.Add(track);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await storage.DeleteAsync(stored.RelativePath, CancellationToken.None); // never leave untracked bytes
            throw;
        }
        return (await MusicTrackReader.ToDtosAsync(db, storage, [track], cancellationToken))[0];
    }

    private static (string ContentType, string Extension)? Sniff(ReadOnlySpan<byte> b)
    {
        if (b.StartsWith("ID3"u8)) return ("audio/mpeg", "mp3");
        if (b.Length >= 2 && b[0] == 0xFF && (b[1] & 0xE0) == 0xE0) return ("audio/mpeg", "mp3"); // MPEG audio frame
        // ISO base media audio: [size]["ftyp"]["M4A " | "M4B "].
        if (b.Length >= 12 && b[4..8].SequenceEqual("ftyp"u8) && (b[8..12].SequenceEqual("M4A "u8) || b[8..12].SequenceEqual("M4B "u8)))
            return ("audio/mp4", "m4a");
        return null;
    }

    internal static ValidationException Invalid(string field, string message) => new([new ValidationFailure(field, message)]);
}

public sealed record UpdateMusicCommand(Guid Id, string Title, MusicMood Mood) : IRequest<MusicTrackDto>;

internal sealed class UpdateMusicHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<UpdateMusicCommand, MusicTrackDto>
{
    public async Task<MusicTrackDto> Handle(UpdateMusicCommand request, CancellationToken cancellationToken)
    {
        var track = await db.MusicTracks.SingleOrDefaultAsync(t => t.Id == request.Id && t.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(MusicTrack), request.Id);
        track.Edit(request.Title, request.Mood, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return (await MusicTrackReader.ToDtosAsync(db, storage, [track], cancellationToken))[0];
    }
}

/// <summary>Removes the track and its file. Campaigns that chose it fall back to automatic music.</summary>
public sealed record DeleteMusicCommand(Guid Id) : IRequest;

internal sealed class DeleteMusicHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage)
    : IRequestHandler<DeleteMusicCommand>
{
    public async Task Handle(DeleteMusicCommand request, CancellationToken cancellationToken)
    {
        var track = await db.MusicTracks.SingleOrDefaultAsync(t => t.Id == request.Id && t.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(MusicTrack), request.Id);
        var file = await db.MediaFiles.SingleOrDefaultAsync(f => f.Id == track.FileId, cancellationToken);
        db.MusicTracks.Remove(track);
        if (file is not null) db.MediaFiles.Remove(file);
        await db.SaveChangesAsync(cancellationToken);
        if (file is not null) await storage.DeleteAsync(file.RelativePath, CancellationToken.None);
    }
}
