using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Application.Features.Webhooks;
using TravelApp.Domain.Media;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Samples;

namespace TravelApp.Application.Features.Samples;

public sealed record SampleFileDto(string Url, string ContentType);

public sealed record SamplePostDto(
    Guid Id,
    SampleScope Scope,
    Guid? CampaignId,
    PostFormat Format,
    IReadOnlyList<SampleFileDto> Files,
    string? ExampleCaption,
    SampleStatus Status,
    string? StyleNotes,
    SamplePace? Pace,
    SampleTextDensity? TextDensity,
    string? MusicMood,
    string? Error,
    DateTimeOffset CreatedAt);

internal sealed class SampleReader(IApplicationDbContext db, IMediaStorage storage)
{
    public async Task<List<SamplePostDto>> ToDtosAsync(IReadOnlyCollection<SamplePost> samples, CancellationToken cancellationToken)
    {
        var fileIds = samples.SelectMany(s => s.FileIds).ToList();
        var files = await db.MediaFiles.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);
        return [.. samples.Select(s => new SamplePostDto(
            s.Id, s.Scope, s.CampaignId, s.Format,
            [.. s.FileIds.Where(files.ContainsKey).Select(id => new SampleFileDto(storage.GetAppUrl(files[id].RelativePath), files[id].ContentType))],
            s.ExampleCaption, s.Status, s.StyleNotes, s.Pace, s.TextDensity, s.MusicMood,
            s.Error is null ? null : "We couldn't read this sample. Try again, or use another file.",
            s.CreatedAt))];
    }
}

/// <summary>Hands a sample to the analyze-sample workflow; a failed dispatch marks it Failed (retryable).</summary>
internal sealed class SampleAnalysisDispatcher(IApplicationDbContext db, IWorkflowDispatcher dispatcher, TimeProvider time, ILogger<SampleAnalysisDispatcher> logger)
{
    public async Task DispatchAsync(SamplePost sample)
    {
        var paths = await db.MediaFiles.AsNoTracking().Where(f => sample.FileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.RelativePath, CancellationToken.None);
        var ownModel = await db.AgencyAiSettings.AsNoTracking().AnyAsync(s => s.AgencyId == sample.AgencyId && s.UseForTagging, CancellationToken.None);
        try
        {
            await dispatcher.DispatchSampleAnalysisAsync(new SampleAnalysisWorkflowRequest(
                sample.Id, sample.AgencyId, sample.Format.ToString(), sample.Format == PostFormat.Reel ? "video" : "image",
                [.. sample.FileIds.Where(paths.ContainsKey).Select(id => paths[id])], sample.ExampleCaption, ownModel), CancellationToken.None);
        }
        catch (UpstreamServiceException ex)
        {
            logger.LogWarning(ex, "Sample analysis dispatch failed for {SampleId}", sample.Id);
            sample.FailAnalysis(ex.Message, time.GetUtcNow());
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }
}

internal static class SampleLookup
{
    /// <summary>Agency samples, or campaign samples of this agency (attached or not).</summary>
    public static async Task<SamplePost> LoadAsync(IApplicationDbContext db, Guid agencyId, Guid id, CancellationToken cancellationToken) =>
        await db.SamplePosts.SingleOrDefaultAsync(s => s.Id == id && s.AgencyId == agencyId, cancellationToken)
        ?? throw new NotFoundException(nameof(SamplePost), id);

    /// <summary>Removes the sample and its files (rows now, bytes after the save succeeds).</summary>
    public static async Task<List<string>> RemoveAsync(IApplicationDbContext db, SamplePost sample, CancellationToken cancellationToken)
    {
        var files = await db.MediaFiles.Where(f => sample.FileIds.Contains(f.Id)).ToListAsync(cancellationToken);
        db.MediaFiles.RemoveRange(files);
        db.SamplePosts.Remove(sample);
        return [.. files.Select(f => f.RelativePath)];
    }
}

// ── Queries ───────────────────────────────────────────────────────────────────

/// <summary>Agency samples (default), a campaign's own samples, or specific ones by id (the builder's uploads).</summary>
public sealed record ListSamplesQuery(Guid? CampaignId, IReadOnlyList<Guid>? Ids) : IRequest<IReadOnlyList<SamplePostDto>>;

internal sealed class ListSamplesHandler(IApplicationDbContext db, ICurrentUser currentUser, SampleReader reader) : IRequestHandler<ListSamplesQuery, IReadOnlyList<SamplePostDto>>
{
    public async Task<IReadOnlyList<SamplePostDto>> Handle(ListSamplesQuery request, CancellationToken cancellationToken)
    {
        var query = db.SamplePosts.AsNoTracking().Where(s => s.AgencyId == currentUser.AgencyId);
        if (request.Ids is { Count: > 0 } ids)
        {
            var list = ids.Take(20).ToList();
            query = query.Where(s => list.Contains(s.Id));
        }
        else if (request.CampaignId is { } campaignId)
        {
            var campaignSamples = await db.Campaigns.AsNoTracking().Where(c => c.Id == campaignId && c.AgencyId == currentUser.AgencyId)
                .Select(c => c.SampleIds).SingleOrDefaultAsync(cancellationToken) ?? [];
            query = query.Where(s => campaignSamples.Contains(s.Id));
        }
        else
        {
            query = query.Where(s => s.Scope == SampleScope.Agency);
        }
        var samples = await query.OrderBy(s => s.Format).ToListAsync(cancellationToken);
        return await reader.ToDtosAsync(samples, cancellationToken);
    }
}

// ── Upload ────────────────────────────────────────────────────────────────────

public sealed record SampleUpload(Stream Content, long Length, string FileName);

/// <summary>
/// Stores an example post for one format and starts reading it. An agency sample replaces that
/// format's previous one; a campaign sample waits to be attached by the campaign that uses it.
/// </summary>
public sealed record UploadSampleCommand(PostFormat Format, SampleScope Scope, IReadOnlyList<SampleUpload> Files, string? ExampleCaption) : IRequest<SamplePostDto>;

internal sealed class UploadSampleHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IMediaStorage storage,
    StorageQuota quota,
    SampleAnalysisDispatcher analysis,
    SampleReader reader,
    TimeProvider time) : IRequestHandler<UploadSampleCommand, SamplePostDto>
{
    public const long MaxImageBytes = 20L * 1024 * 1024;
    public const long MaxVideoBytes = 200L * 1024 * 1024;

    public async Task<SamplePostDto> Handle(UploadSampleCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Format)) throw Invalid("format", "Choose a post format.");
        if (!Enum.IsDefined(request.Scope)) throw Invalid("scope", "Unknown sample scope.");
        var (min, max) = SamplePost.ExpectedFiles(request.Format);
        if (request.Files.Count < min || request.Files.Count > max)
            throw Invalid("files", request.Format == PostFormat.Carousel ? $"Choose {min} to {max} images for a carousel sample."
                : request.Format == PostFormat.Reel ? "Choose one video." : "Choose one image.");
        if (request.ExampleCaption is { Length: > SamplePost.MaxCaptionLength })
            throw Invalid("exampleCaption", $"Keep the example caption under {SamplePost.MaxCaptionLength} characters.");

        var wantVideo = request.Format == PostFormat.Reel;
        var kinds = new List<(string ContentType, string Extension)>();
        foreach (var file in request.Files)
        {
            if (file.Length <= 0) throw Invalid("files", "One of the files is empty.");
            if (!file.Content.CanSeek) throw new InvalidOperationException("Upload streams must be seekable to sniff their type.");
            var header = new byte[16];
            var read = await file.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
            file.Content.Position = 0;
            var kind = Sniff(header.AsSpan(0, read));
            if (kind is null || kind.Value.IsVideo != wantVideo)
                throw Invalid("files", wantVideo ? "Use an MP4, MOV or WebM video." : "Use JPEG, PNG or WebP images.");
            var limit = wantVideo ? MaxVideoBytes : MaxImageBytes;
            if (file.Length > limit) throw Invalid("files", $"{(wantVideo ? "Videos" : "Images")} can be up to {limit / (1024 * 1024)} MB.");
            kinds.Add((kind.Value.ContentType, kind.Value.Extension));
        }

        var agencyId = currentUser.AgencyId;
        await quota.EnsureCanStoreAsync(agencyId, request.Files.Sum(f => f.Length), cancellationToken);

        var now = time.GetUtcNow();
        var stored = new List<StoredFile>();
        SamplePost sample;
        List<string> replacedPaths = [];
        try
        {
            var mediaFiles = new List<MediaFile>();
            for (var i = 0; i < request.Files.Count; i++)
            {
                var saved = await storage.SaveAsync(agencyId, MediaKind.Sample, request.Files[i].Content, kinds[i].Extension, cancellationToken);
                stored.Add(saved);
                mediaFiles.Add(MediaFile.Create(agencyId, MediaKind.Sample, saved.RelativePath, kinds[i].ContentType, saved.SizeBytes, null, null, now));
            }
            sample = SamplePost.Create(agencyId, request.Scope, request.Format, [.. mediaFiles.Select(f => f.Id)], request.ExampleCaption, now);

            if (request.Scope == SampleScope.Agency
                && await db.SamplePosts.SingleOrDefaultAsync(s => s.AgencyId == agencyId && s.Scope == SampleScope.Agency && s.Format == request.Format, cancellationToken) is { } previous)
            {
                replacedPaths = await SampleLookup.RemoveAsync(db, previous, cancellationToken);
                await db.SaveChangesAsync(cancellationToken); // free the one-per-format slot first
            }

            db.MediaFiles.AddRange(mediaFiles);
            db.SamplePosts.Add(sample);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            foreach (var file in stored) await storage.DeleteAsync(file.RelativePath, CancellationToken.None); // never leave untracked bytes
            throw;
        }
        foreach (var path in replacedPaths) await storage.DeleteAsync(path, CancellationToken.None);

        await analysis.DispatchAsync(sample);
        return (await reader.ToDtosAsync([sample], cancellationToken))[0];
    }

    private readonly record struct Kind(bool IsVideo, string ContentType, string Extension);

    private static Kind? Sniff(ReadOnlySpan<byte> b)
    {
        if (b.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return new(false, "image/jpeg", "jpg");
        if (b.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return new(false, "image/png", "png");
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return new(false, "image/webp", "webp");
        if (b.StartsWith((ReadOnlySpan<byte>)[0x1A, 0x45, 0xDF, 0xA3])) return new(true, "video/webm", "webm");
        if (b.Length >= 12 && b[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = b[8..12];
            if (brand.SequenceEqual("qt  "u8)) return new(true, "video/quicktime", "mov");
            if (brand.StartsWith("hei"u8) || brand.StartsWith("mif1"u8) || brand.StartsWith("avif"u8) || brand.StartsWith("M4A"u8)) return null;
            return new(true, "video/mp4", "mp4");
        }
        return null;
    }

    private static ValidationException Invalid(string field, string message) => new([new ValidationFailure(field, message)]);
}

// ── Edit, retry, remove ───────────────────────────────────────────────────────

public sealed record UpdateSampleCaptionCommand(Guid Id, string? ExampleCaption) : IRequest<SamplePostDto>;

internal sealed class UpdateSampleCaptionHandler(IApplicationDbContext db, ICurrentUser currentUser, SampleReader reader, TimeProvider time)
    : IRequestHandler<UpdateSampleCaptionCommand, SamplePostDto>
{
    public async Task<SamplePostDto> Handle(UpdateSampleCaptionCommand request, CancellationToken cancellationToken)
    {
        var sample = await SampleLookup.LoadAsync(db, currentUser.AgencyId, request.Id, cancellationToken);
        sample.SetCaption(request.ExampleCaption, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return (await reader.ToDtosAsync([sample], cancellationToken))[0];
    }
}

public sealed record RetrySampleCommand(Guid Id) : IRequest<SamplePostDto>;

internal sealed class RetrySampleHandler(IApplicationDbContext db, ICurrentUser currentUser, SampleAnalysisDispatcher analysis, SampleReader reader, TimeProvider time)
    : IRequestHandler<RetrySampleCommand, SamplePostDto>
{
    public async Task<SamplePostDto> Handle(RetrySampleCommand request, CancellationToken cancellationToken)
    {
        var sample = await SampleLookup.LoadAsync(db, currentUser.AgencyId, request.Id, cancellationToken);
        if (sample.Status == SampleStatus.Analyzing) throw new ConflictException("This sample is still being read.");
        sample.RetryAnalysis(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await analysis.DispatchAsync(sample);
        return (await reader.ToDtosAsync([sample], cancellationToken))[0];
    }
}

/// <summary>Removes an agency sample, or a campaign sample that no campaign uses yet.</summary>
public sealed record DeleteSampleCommand(Guid Id) : IRequest;

internal sealed class DeleteSampleHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage) : IRequestHandler<DeleteSampleCommand>
{
    public async Task Handle(DeleteSampleCommand request, CancellationToken cancellationToken)
    {
        var sample = await SampleLookup.LoadAsync(db, currentUser.AgencyId, request.Id, cancellationToken);
        if (sample.CampaignId is not null) throw new ConflictException("This sample belongs to a campaign and stays with it.");
        var paths = await SampleLookup.RemoveAsync(db, sample, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var path in paths) await storage.DeleteAsync(path, CancellationToken.None);
    }
}

// ── Workflow callback and housekeeping ────────────────────────────────────────

/// <summary>n8n callback with what the AI noticed in a sample (or why it couldn't read it).</summary>
public sealed record SampleAnalyzedWebhookCommand(
    Guid SampleId,
    bool Succeeded,
    string? Error,
    string? StyleNotes,
    SamplePace? Pace,
    SampleTextDensity? TextDensity,
    string? MusicMood) : IRequest<WebhookAck>;

internal sealed class SampleAnalyzedWebhookValidator : AbstractValidator<SampleAnalyzedWebhookCommand>
{
    private static readonly string[] Moods = ["upbeat", "cinematic", "chill", "epic", "romantic"];

    public SampleAnalyzedWebhookValidator()
    {
        RuleFor(x => x.SampleId).NotEmpty();
        RuleFor(x => x.Error).MaximumLength(2000);
        RuleFor(x => x.StyleNotes).NotEmpty().When(x => x.Succeeded);
        RuleFor(x => x.StyleNotes).MaximumLength(4000);
        RuleFor(x => x.Pace).IsInEnum();
        RuleFor(x => x.TextDensity).IsInEnum();
        RuleFor(x => x.MusicMood).Must(m => m is null || Moods.Contains(m.ToLowerInvariant())).WithMessage("Unknown music mood.");
    }
}

internal sealed class SampleAnalyzedWebhookHandler(IApplicationDbContext db, TimeProvider time, ILogger<SampleAnalyzedWebhookHandler> logger)
    : IRequestHandler<SampleAnalyzedWebhookCommand, WebhookAck>
{
    public async Task<WebhookAck> Handle(SampleAnalyzedWebhookCommand request, CancellationToken cancellationToken)
    {
        var sample = await db.SamplePosts.SingleOrDefaultAsync(s => s.Id == request.SampleId, cancellationToken);
        if (sample is null) return WebhookAck.Ignored("The sample was removed.");
        if (sample.Status != SampleStatus.Analyzing) return WebhookAck.Ignored($"Sample is {sample.Status}.");

        var now = time.GetUtcNow();
        if (request.Succeeded)
            sample.CompleteAnalysis(request.StyleNotes!, request.Pace, request.TextDensity, request.MusicMood, now);
        else
        {
            logger.LogWarning("Sample {SampleId} couldn't be analysed: {Error}", sample.Id, request.Error);
            sample.FailAnalysis(request.Error ?? "Analysis failed without an error message.", now);
        }
        await db.SaveChangesAsync(cancellationToken);
        return WebhookAck.Accepted();
    }
}

/// <summary>
/// Marks samples stuck in Analyzing as failed (retryable) and deletes campaign samples that were
/// uploaded in the builder but never used by a campaign. Run by the background scheduler.
/// </summary>
public sealed record CleanUpSamplesCommand : IRequest<int>;

internal sealed class CleanUpSamplesHandler(IApplicationDbContext db, IMediaStorage storage, TimeProvider time) : IRequestHandler<CleanUpSamplesCommand, int>
{
    public static readonly TimeSpan AnalysisTimeout = TimeSpan.FromMinutes(20);
    public static readonly TimeSpan UnusedLifetime = TimeSpan.FromHours(24);

    public async Task<int> Handle(CleanUpSamplesCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var stuckBefore = now - AnalysisTimeout;
        var stuck = await db.SamplePosts.Where(s => s.Status == SampleStatus.Analyzing && s.UpdatedAt < stuckBefore).Take(50).ToListAsync(cancellationToken);
        foreach (var sample in stuck) sample.FailAnalysis("Reading the sample didn't finish.", now);

        var unusedBefore = now - UnusedLifetime;
        var unused = await db.SamplePosts.Where(s => s.Scope == SampleScope.Campaign && s.CampaignId == null && s.CreatedAt < unusedBefore).Take(50).ToListAsync(cancellationToken);
        var paths = new List<string>();
        foreach (var sample in unused) paths.AddRange(await SampleLookup.RemoveAsync(db, sample, cancellationToken));

        if (stuck.Count + unused.Count == 0) return 0;
        await db.SaveChangesAsync(cancellationToken);
        foreach (var path in paths) await storage.DeleteAsync(path, CancellationToken.None);
        return stuck.Count + unused.Count;
    }
}
