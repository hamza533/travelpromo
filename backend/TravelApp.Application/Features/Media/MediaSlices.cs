using TravelApp.Application.Common;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Domain.Media;

namespace TravelApp.Application.Features.Media;

public sealed record MediaAssetDto(
    Guid Id,
    MediaAssetType Type,
    MediaAssetStatus Status,
    string Title,
    string OriginalFileName,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> AiTags,
    string? AiDescription,
    bool HasEmbedding,
    string Url,
    string? PosterUrl,
    int? Width,
    int? Height,
    double? DurationSeconds,
    long SizeBytes,
    string? ProcessingError,
    DateTimeOffset CreatedAt,
    bool IsAiGenerated,
    Guid? FolderId = null);

/// <summary>Builds DTOs with URLs and sizes from the asset's MediaFiles.</summary>
internal sealed class MediaAssetReader(IApplicationDbContext db, IMediaStorage storage)
{
    public async Task<List<MediaAssetDto>> ToDtosAsync(IReadOnlyCollection<MediaAsset> assets, CancellationToken cancellationToken)
    {
        var fileIds = assets.Select(a => a.FileId).Concat(assets.Where(a => a.PosterFileId is not null).Select(a => a.PosterFileId!.Value)).ToList();
        var files = await db.MediaFiles.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);

        return [.. assets.Select(a =>
        {
            var file = files.GetValueOrDefault(a.FileId);
            var poster = a.PosterFileId is { } p ? files.GetValueOrDefault(p) : null;
            return new MediaAssetDto(
                a.Id, a.Type, a.Status, a.Title, a.OriginalFileName, a.Tags, a.AiTags, a.AiDescription, a.Embedding is not null,
                file is null ? string.Empty : storage.GetAppUrl(file.RelativePath),
                poster is null ? null : storage.GetAppUrl(poster.RelativePath),
                a.Width, a.Height, a.DurationSeconds,
                (file?.SizeBytes ?? 0) + (poster?.SizeBytes ?? 0),
                FriendlyErrors.For(a.ProcessingError, ErrorArea.Media), a.CreatedAt, a.IsAiGenerated, a.FolderId);
        })];
    }

    public async Task<MediaAssetDto> ToDtoAsync(MediaAsset asset, CancellationToken cancellationToken) =>
        (await ToDtosAsync([asset], cancellationToken))[0];
}

/// <summary>Hands an asset to the n8n media workflow (normalize → AI tags → embedding).</summary>
internal sealed class MediaProcessingDispatcher(
    IApplicationDbContext db,
    IWorkflowDispatcher dispatcher,
    TimeProvider time,
    ILogger<MediaProcessingDispatcher> logger)
{
    public async Task DispatchAsync(MediaAsset asset)
    {
        var file = await db.MediaFiles.AsNoTracking().SingleAsync(f => f.Id == asset.FileId, CancellationToken.None);
        var ownModel = await db.AgencyAiSettings.AsNoTracking().AnyAsync(s => s.AgencyId == asset.AgencyId && s.UseForTagging, CancellationToken.None);
        try
        {
            await dispatcher.DispatchMediaProcessingAsync(new MediaProcessingWorkflowRequest(
                asset.Id, asset.AgencyId, asset.Type.ToString(), file.RelativePath, file.ContentType, asset.Title, asset.Tags, ownModel), CancellationToken.None);
        }
        catch (UpstreamServiceException ex)
        {
            logger.LogWarning(ex, "Media processing dispatch failed for asset {AssetId}", asset.Id);
            asset.FailProcessing(ex.Message, time.GetUtcNow());
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }
}

// ── Upload ────────────────────────────────────────────────────────────────────

// FolderId: a media-library folder to file it in (null = unfiled).
public sealed record UploadMediaCommand(Stream Content, long Length, string FileName, string? Title, IReadOnlyList<string>? Tags, Guid? FolderId = null)
    : IRequest<MediaAssetDto>;

internal sealed class UploadMediaHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IMediaStorage storage,
    StorageQuota quota,
    MediaProcessingDispatcher processing,
    MediaAssetReader reader,
    TimeProvider time) : IRequestHandler<UploadMediaCommand, MediaAssetDto>
{
    public const long MaxPhotoBytes = 20L * 1024 * 1024;
    public const long MaxVideoBytes = 500L * 1024 * 1024;
    /// <summary>Poster frame + normalized copy overhead before the original is replaced.</summary>
    private const long ProcessingHeadroomBytes = 1024 * 1024;

    public async Task<MediaAssetDto> Handle(UploadMediaCommand request, CancellationToken cancellationToken)
    {
        if (request.Length <= 0) throw Invalid("Choose a photo or video.");
        if (!request.Content.CanSeek) throw new InvalidOperationException("Upload streams must be seekable to sniff their type.");

        var header = new byte[16];
        var read = await request.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        request.Content.Position = 0;
        var kind = Sniff(header.AsSpan(0, read)) ?? throw Invalid("Use a JPEG, PNG or WebP photo, or an MP4, MOV or WebM video.");

        var max = kind.Type == MediaAssetType.Photo ? MaxPhotoBytes : MaxVideoBytes;
        if (request.Length > max) throw Invalid($"{(kind.Type == MediaAssetType.Photo ? "Photos" : "Videos")} can be up to {max / (1024 * 1024)} MB.");

        var agencyId = currentUser.AgencyId;
        if (request.FolderId is { } folderId
            && !await db.Folders.AnyAsync(f => f.Id == folderId && f.AgencyId == agencyId && f.Section == Domain.Folders.FolderSection.Media, cancellationToken))
            throw new NotFoundException("Folder", folderId);
        await quota.EnsureCanStoreAsync(agencyId, request.Length + ProcessingHeadroomBytes, cancellationToken);

        var stored = await storage.SaveAsync(agencyId, MediaKind.Upload, request.Content, kind.Extension, cancellationToken);
        var now = time.GetUtcNow();
        MediaAsset asset;
        try
        {
            var file = MediaFile.Create(agencyId, MediaKind.Upload, stored.RelativePath, kind.ContentType, stored.SizeBytes, null, null, now);
            asset = MediaAsset.Upload(agencyId, kind.Type, file.Id, Path.GetFileName(request.FileName), request.Title, request.Tags, now);
            if (request.FolderId is not null) asset.MoveToFolder(request.FolderId);
            db.MediaFiles.Add(file);
            db.MediaAssets.Add(asset);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await storage.DeleteAsync(stored.RelativePath, CancellationToken.None); // never leave untracked bytes
            throw;
        }

        await processing.DispatchAsync(asset);
        return await reader.ToDtoAsync(asset, cancellationToken);
    }

    private sealed record Kind(MediaAssetType Type, string ContentType, string Extension);

    private static Kind? Sniff(ReadOnlySpan<byte> b)
    {
        if (b.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return new(MediaAssetType.Photo, "image/jpeg", "jpg");
        if (b.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return new(MediaAssetType.Photo, "image/png", "png");
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return new(MediaAssetType.Photo, "image/webp", "webp");
        if (b.StartsWith((ReadOnlySpan<byte>)[0x1A, 0x45, 0xDF, 0xA3])) return new(MediaAssetType.Video, "video/webm", "webm");
        // ISO base media: [size]["ftyp"][major brand]. "qt  " is QuickTime (iPhone .mov).
        if (b.Length >= 12 && b[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = b[8..12];
            if (brand.SequenceEqual("qt  "u8)) return new(MediaAssetType.Video, "video/quicktime", "mov");
            if (brand.StartsWith("hei"u8) || brand.StartsWith("mif1"u8) || brand.StartsWith("avif"u8)) return null; // HEIC/AVIF stills
            return new(MediaAssetType.Video, "video/mp4", "mp4");
        }
        return null;
    }

    private static ValidationException Invalid(string message) => new([new ValidationFailure("file", message)]);
}

// ── Queries ───────────────────────────────────────────────────────────────────

public sealed record ListMediaQuery(MediaAssetType? Type, MediaAssetStatus? Status, string? Search, string? Tag, Folders.FolderFilter? Folder = null) : IRequest<IReadOnlyList<MediaAssetDto>>;

internal sealed class ListMediaHandler(IApplicationDbContext db, ICurrentUser currentUser, MediaAssetReader reader)
    : IRequestHandler<ListMediaQuery, IReadOnlyList<MediaAssetDto>>
{
    public async Task<IReadOnlyList<MediaAssetDto>> Handle(ListMediaQuery request, CancellationToken cancellationToken)
    {
        var query = db.MediaAssets.AsNoTracking().Where(a => a.AgencyId == currentUser.AgencyId);
        if (request.Folder is { } folder)
            query = folder.Unfiled ? query.Where(a => a.FolderId == null) : query.Where(a => a.FolderId == folder.FolderId);
        if (request.Type is { } type) query = query.Where(a => a.Type == type);
        if (request.Status is { } status) query = query.Where(a => a.Status == status);
        if (!string.IsNullOrWhiteSpace(request.Tag))
        {
            var tag = request.Tag.Trim().ToLowerInvariant();
            query = query.Where(a => a.Tags.Contains(tag) || a.AiTags.Contains(tag));
        }
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(a => a.Title.ToLower().Contains(term)
                                     || (a.AiDescription != null && a.AiDescription.ToLower().Contains(term))
                                     || a.Tags.Contains(term) || a.AiTags.Contains(term));
        }

        var assets = await query.OrderByDescending(a => a.CreatedAt).Take(300).ToListAsync(cancellationToken);
        return await reader.ToDtosAsync(assets, cancellationToken);
    }
}

public sealed record MediaTagCount(string Tag, int Count);

/// <summary>Most used tags (user + AI) for the library's filter chips.</summary>
public sealed record ListMediaTagsQuery : IRequest<IReadOnlyList<MediaTagCount>>;

internal sealed class ListMediaTagsHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<ListMediaTagsQuery, IReadOnlyList<MediaTagCount>>
{
    public async Task<IReadOnlyList<MediaTagCount>> Handle(ListMediaTagsQuery request, CancellationToken cancellationToken)
    {
        var rows = await db.MediaAssets.AsNoTracking()
            .Where(a => a.AgencyId == currentUser.AgencyId)
            .Select(a => new { a.Tags, a.AiTags })
            .ToListAsync(cancellationToken);
        return [.. rows
            .SelectMany(r => r.Tags.Concat(r.AiTags).Distinct())
            .GroupBy(t => t)
            .Select(g => new MediaTagCount(g.Key, g.Count()))
            .OrderByDescending(t => t.Count).ThenBy(t => t.Tag)
            .Take(30)];
    }
}

// ── Edit / delete / retry ─────────────────────────────────────────────────────

public sealed record UpdateMediaCommand(Guid AssetId, string Title, IReadOnlyList<string>? Tags) : IRequest<MediaAssetDto>;

internal sealed class UpdateMediaValidator : AbstractValidator<UpdateMediaCommand>
{
    public UpdateMediaValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Tags).Must(t => t is null || t.Count <= MediaAsset.MaxTags).WithMessage($"At most {MediaAsset.MaxTags} tags.");
    }
}

internal sealed class UpdateMediaHandler(IApplicationDbContext db, ICurrentUser currentUser, MediaAssetReader reader, TimeProvider time)
    : IRequestHandler<UpdateMediaCommand, MediaAssetDto>
{
    public async Task<MediaAssetDto> Handle(UpdateMediaCommand request, CancellationToken cancellationToken)
    {
        var asset = await MediaLookup.LoadAsync(db, currentUser.AgencyId, request.AssetId, cancellationToken);
        asset.Edit(request.Title, request.Tags ?? [], time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await reader.ToDtoAsync(asset, cancellationToken);
    }
}

/// <summary>Deletes the asset and its files, freeing the space. Videos already rendered keep working (they're separate files).</summary>
public sealed record DeleteMediaCommand(Guid AssetId) : IRequest;

internal sealed class DeleteMediaHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage) : IRequestHandler<DeleteMediaCommand>
{
    public async Task Handle(DeleteMediaCommand request, CancellationToken cancellationToken)
    {
        var asset = await MediaLookup.LoadAsync(db, currentUser.AgencyId, request.AssetId, cancellationToken);
        var fileIds = new[] { asset.FileId, asset.PosterFileId ?? Guid.Empty };
        var files = await db.MediaFiles.Where(f => fileIds.Contains(f.Id)).ToListAsync(cancellationToken);

        db.MediaAssets.Remove(asset);
        db.MediaFiles.RemoveRange(files);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var file in files)
            await storage.DeleteAsync(file.RelativePath, CancellationToken.None);
    }
}

public sealed record ReprocessMediaCommand(Guid AssetId) : IRequest<MediaAssetDto>;

internal sealed class ReprocessMediaHandler(
    IApplicationDbContext db, ICurrentUser currentUser, MediaProcessingDispatcher processing, MediaAssetReader reader, TimeProvider time)
    : IRequestHandler<ReprocessMediaCommand, MediaAssetDto>
{
    public async Task<MediaAssetDto> Handle(ReprocessMediaCommand request, CancellationToken cancellationToken)
    {
        var asset = await MediaLookup.LoadAsync(db, currentUser.AgencyId, request.AssetId, cancellationToken);
        asset.RetryProcessing(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await processing.DispatchAsync(asset);
        return await reader.ToDtoAsync(asset, cancellationToken);
    }
}

/// <summary>
/// Scheduler tick: uploads whose workflow never called back (n8n restarted mid-run, renderer
/// crashed) become Failed so the user can retry instead of watching "Processing" forever.
/// </summary>
public sealed record FailStaleMediaProcessingCommand : IRequest<int>;

internal sealed class FailStaleMediaProcessingHandler(IApplicationDbContext db, TimeProvider time) : IRequestHandler<FailStaleMediaProcessingCommand, int>
{
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(30);

    public async Task<int> Handle(FailStaleMediaProcessingCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var cutoff = now - Timeout;
        var stale = await db.MediaAssets
            .Where(a => a.Status == MediaAssetStatus.Processing && a.UpdatedAt < cutoff)
            .Take(50)
            .ToListAsync(cancellationToken);
        foreach (var asset in stale)
            asset.FailProcessing("Processing didn't finish. Try again.", now);
        if (stale.Count > 0) await db.SaveChangesAsync(cancellationToken);
        return stale.Count;
    }
}

internal static class MediaLookup
{
    public static async Task<MediaAsset> LoadAsync(IApplicationDbContext db, Guid agencyId, Guid assetId, CancellationToken cancellationToken) =>
        await db.MediaAssets.SingleOrDefaultAsync(a => a.Id == assetId && a.AgencyId == agencyId, cancellationToken)
        ?? throw new NotFoundException(nameof(MediaAsset), assetId);
}
