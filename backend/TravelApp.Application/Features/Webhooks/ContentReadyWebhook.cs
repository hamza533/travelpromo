using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Features.Campaigns;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;
using TravelApp.Domain.Media;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Webhooks;

/// <summary>
/// n8n callback once a generation round has rendered (or failed). Each generated post lists the
/// files the renderer wrote into the shared media volume; they become MediaFiles (counted toward
/// the agency's storage) and draft Posts for the review screen.
/// </summary>
public sealed record ContentReadyWebhookCommand(
    Guid CampaignId,
    int GenerationRound,
    bool Succeeded,
    string? Error,
    IReadOnlyList<GeneratedPost>? Posts,
    // AI footage: clips the video model returned (billed, even when storing or rendering them failed),
    // and the ones the renderer stored, which become media-library assets.
    int? AiClipsGenerated = null,
    int? AiSecondsGenerated = null,
    IReadOnlyList<GeneratedClip>? AiClips = null) : IRequest<WebhookAck>;

public sealed record GeneratedClip(
    string RelativePath,
    string? PosterRelativePath,
    int Width,
    int Height,
    double? DurationSeconds,
    VideoConcept Concept,
    string? Prompt,
    IReadOnlyList<string>? Keywords);

public sealed record GeneratedPost(
    PostFormat Format,
    VideoConcept Concept,
    string Headline,
    string Caption,
    IReadOnlyList<string>? Hashtags,
    IReadOnlyList<string>? SearchKeywords,
    decimal AiScore,
    string? AiRationale,
    int? DurationSeconds,
    IReadOnlyList<GeneratedFile> Files);

public sealed record GeneratedFile(string RelativePath, string ContentType, PostAssetRole Role, int Order, int? Width, int? Height);

internal sealed class ContentReadyWebhookValidator : AbstractValidator<ContentReadyWebhookCommand>
{
    public ContentReadyWebhookValidator()
    {
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.GenerationRound).GreaterThan(0);
        RuleFor(x => x.Error).MaximumLength(2000);
        RuleFor(x => x.AiClipsGenerated).InclusiveBetween(0, 50);
        RuleFor(x => x.AiSecondsGenerated).InclusiveBetween(0, 1000);
        RuleFor(x => x.AiClips).Must(c => c is null || c.Count <= 12).WithMessage("At most 12 AI clips per round.");
        RuleForEach(x => x.AiClips).ChildRules(clip =>
        {
            clip.RuleFor(c => c.RelativePath).NotEmpty().MaximumLength(400);
            clip.RuleFor(c => c.PosterRelativePath).MaximumLength(400);
            clip.RuleFor(c => c.Width).GreaterThan(0);
            clip.RuleFor(c => c.Height).GreaterThan(0);
            clip.RuleFor(c => c.Concept).IsInEnum();
            clip.RuleFor(c => c.Prompt).MaximumLength(2000);
            clip.RuleFor(c => c.Keywords).Must(k => k is null || k.Count <= 10);
        });

        When(x => x.Succeeded, () =>
        {
            RuleFor(x => x.Posts).NotEmpty().Must(p => p!.Count <= 12).WithMessage("At most 12 posts per round.");
            RuleForEach(x => x.Posts).SetValidator(new GeneratedPostValidator());
        });
    }
}

/// <summary>One rendered post, as delivered by content-ready (all of them) or post-ready (one at a time).</summary>
internal sealed class GeneratedPostValidator : AbstractValidator<GeneratedPost>
{
    private static readonly string[] ContentTypes = ["video/mp4", "image/jpeg"];

    public GeneratedPostValidator()
    {
        RuleFor(p => p.Format).IsInEnum();
        RuleFor(p => p.Concept).IsInEnum();
        RuleFor(p => p.Headline).NotEmpty().MaximumLength(300);
        RuleFor(p => p.Caption).MaximumLength(2200);
        RuleFor(p => p.AiScore).InclusiveBetween(0, 100);
        RuleFor(p => p.AiRationale).MaximumLength(2000);
        RuleFor(p => p.Hashtags).Must(h => h is null || h.Count <= 30);
        RuleFor(p => p.SearchKeywords).Must(k => k is null || k.Count <= 10);
        RuleFor(p => p.Files).NotEmpty().Must(f => f.Count <= 11);
        RuleForEach(p => p.Files).ChildRules(file =>
        {
            file.RuleFor(f => f.RelativePath).NotEmpty().MaximumLength(400)
                .Must(path => !path.Contains("..") && !path.StartsWith('/') && !path.Contains('\\'))
                .WithMessage("Invalid media path.");
            file.RuleFor(f => f.ContentType).Must(ContentTypes.Contains).WithMessage("Only MP4 and JPEG renders are accepted.");
            file.RuleFor(f => f.Role).IsInEnum();
        });
    }
}

/// <summary>
/// Turns a rendered post into MediaFiles (counted toward storage) and a draft Post. Shared by the
/// per-post callback (posts appear while the round is still rendering) and the final one, so a post
/// already delivered one at a time is never added twice.
/// </summary>
internal static class RenderedPosts
{
    /// <summary>Adds the post unless the round already has it. Returns false (with a reason in
    /// <paramref name="problems"/>) when its files can't be used.</summary>
    public static async Task<bool> AddAsync(
        IApplicationDbContext db, IMediaStorage storage, Campaign campaign, int round, GeneratedPost generated,
        DateTimeOffset now, List<string> problems, CancellationToken cancellationToken)
    {
        if (db.Posts.Local.Any(p => p.CampaignId == campaign.Id && p.GenerationRound == round && p.Format == generated.Format && p.Concept == generated.Concept)
            || await db.Posts.AnyAsync(p => p.CampaignId == campaign.Id && p.GenerationRound == round && p.Format == generated.Format && p.Concept == generated.Concept, cancellationToken))
            return true;

        // The renderer may only write below the campaign agency's own render folder.
        var allowedPrefix = $"renders/{campaign.AgencyId:N}/";
        var files = new List<MediaFile>();
        var assets = new List<PostAsset>();
        foreach (var file in generated.Files)
        {
            if (!file.RelativePath.StartsWith(allowedPrefix, StringComparison.Ordinal))
            {
                problems.Add($"{generated.Format}/{generated.Concept}: file outside the agency's folder");
                return false;
            }
            // Trust the disk, not the caller, for what counts toward the quota.
            var size = await storage.GetSizeAsync(file.RelativePath, cancellationToken);
            if (size is null)
            {
                problems.Add($"{generated.Format}/{generated.Concept}: {file.RelativePath} not found");
                return false;
            }
            var media = MediaFile.Create(campaign.AgencyId, MediaKind.Render, file.RelativePath, file.ContentType, size.Value, file.Width, file.Height, now);
            files.Add(media);
            assets.Add(new PostAsset(file.Role, file.Order, media.Id, null));
        }

        try
        {
            var post = Post.CreateDraft(
                campaign.AgencyId, campaign.Id, round, generated.Format, generated.Concept,
                generated.Headline, generated.Caption, generated.Hashtags ?? [], generated.SearchKeywords ?? [],
                generated.AiScore, generated.AiRationale, generated.DurationSeconds, assets, now,
                campaign.CopySource == CopySource.Supplied ? campaign.CopyToolName ?? "Connected tool" : null);
            db.MediaFiles.AddRange(files);
            db.Posts.Add(post);
            return true;
        }
        catch (DomainException ex)
        {
            problems.Add($"{generated.Format}/{generated.Concept}: {ex.Message}");
            return false;
        }
    }
}

internal sealed class ContentReadyWebhookHandler(
    IApplicationDbContext db,
    IMediaStorage storage,
    AiFootage aiFootage,
    TimeProvider time,
    ILogger<ContentReadyWebhookHandler> logger) : IRequestHandler<ContentReadyWebhookCommand, WebhookAck>
{
    /// <summary>Stores the round's AI clips as library assets (paid for, so kept even when the round failed).</summary>
    private async Task SaveAiClipsAsync(Campaign campaign, IReadOnlyList<GeneratedClip>? clips, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (clips is not { Count: > 0 }) return;
        var allowedPrefix = $"renders/{campaign.AgencyId:N}/media/";
        bool Safe(string? path) => path is not null && path.StartsWith(allowedPrefix, StringComparison.Ordinal)
            && !path.Contains("..") && !path.Contains('\\');

        var index = 0;
        foreach (var clip in clips)
        {
            index++;
            if (!Safe(clip.RelativePath) || (clip.PosterRelativePath is not null && !Safe(clip.PosterRelativePath)))
            {
                logger.LogWarning("Campaign {CampaignId}: AI clip outside the agency's media folder skipped", campaign.Id);
                continue;
            }
            if (await db.MediaFiles.AnyAsync(f => f.RelativePath == clip.RelativePath, cancellationToken)) continue; // duplicate delivery
            var size = await storage.GetSizeAsync(clip.RelativePath, cancellationToken);
            if (size is null) continue;

            var video = MediaFile.Create(campaign.AgencyId, MediaKind.Upload, clip.RelativePath, "video/mp4", size.Value, clip.Width, clip.Height, now);
            db.MediaFiles.Add(video);
            MediaFile? poster = null;
            if (clip.PosterRelativePath is { } posterPath && await storage.GetSizeAsync(posterPath, cancellationToken) is { } posterSize)
            {
                poster = MediaFile.Create(campaign.AgencyId, MediaKind.Upload, posterPath, "image/jpeg", posterSize, null, null, now);
                db.MediaFiles.Add(poster);
            }
            db.MediaAssets.Add(MediaAsset.AiGenerated(
                campaign.AgencyId, campaign.Id, video.Id, poster?.Id,
                $"AI · {campaign.Destination} · {clip.Concept} {index}",
                [campaign.Destination, .. clip.Keywords ?? []],
                clip.Prompt ?? string.Empty,
                clip.Width, clip.Height, clip.DurationSeconds, now));
        }
    }

    public async Task<WebhookAck> Handle(ContentReadyWebhookCommand request, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.SingleOrDefaultAsync(c => c.Id == request.CampaignId, cancellationToken)
            ?? throw new NotFoundException(nameof(Campaign), request.CampaignId);

        var now = time.GetUtcNow();

        // Late result from a superseded round, or a duplicate delivery of one already processed.
        if (!campaign.IsCurrentRound(request.GenerationRound) || !campaign.IsGenerating)
        {
            logger.LogInformation(
                "Ignoring content-ready for campaign {CampaignId} round {Round} (current round {Current}, status {Status})",
                campaign.Id, request.GenerationRound, campaign.GenerationRound, campaign.Status);
            // Its AI clips are already stored on disk and paid for: still add them to the library so
            // they're visible, reusable and counted in storage (duplicates are skipped by path).
            await SaveAiClipsAsync(campaign, request.AiClips, now, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return WebhookAck.Ignored($"Campaign is {campaign.Status} at round {campaign.GenerationRound}.");
        }

        await aiFootage.SettleAsync(campaign, request.AiClipsGenerated ?? 0, request.AiSecondsGenerated ?? 0, cancellationToken);
        await SaveAiClipsAsync(campaign, request.AiClips, now, cancellationToken);

        // Posts that already arrived one at a time are reviewable: keep the round rather than fail it.
        if (!request.Succeeded && await db.Posts.AnyAsync(p => p.CampaignId == campaign.Id && p.GenerationRound == request.GenerationRound, cancellationToken))
        {
            logger.LogWarning("Campaign {CampaignId} round {Round} ended with an error after some posts were ready: {Error}",
                campaign.Id, request.GenerationRound, request.Error);
            campaign.CompleteRound(request.GenerationRound, now);
            await db.SaveChangesAsync(cancellationToken);
            return WebhookAck.Accepted();
        }

        if (!request.Succeeded)
        {
            campaign.MarkGenerationFailed(request.GenerationRound, request.Error ?? "Generation failed without an error message.", now);
            await db.SaveChangesAsync(cancellationToken);
            return WebhookAck.Accepted();
        }

        // Most posts usually arrived one at a time already (post-ready); this adds any that didn't.
        var problems = new List<string>();
        foreach (var generated in request.Posts!.DistinctBy(p => (p.Format, p.Concept)))
            await RenderedPosts.AddAsync(db, storage, campaign, request.GenerationRound, generated, now, problems, cancellationToken);

        if (problems.Count > 0)
            logger.LogWarning("Campaign {CampaignId} round {Round}: skipped posts: {Problems}", campaign.Id, request.GenerationRound, string.Join("; ", problems));

        var created = db.Posts.Local.Count(p => p.CampaignId == campaign.Id && p.GenerationRound == request.GenerationRound)
            + await db.Posts.CountAsync(p => p.CampaignId == campaign.Id && p.GenerationRound == request.GenerationRound, cancellationToken);
        if (created == 0)
            campaign.MarkGenerationFailed(request.GenerationRound, $"No usable posts were produced. {string.Join("; ", problems)}".Trim(), now);
        else
            campaign.CompleteRound(request.GenerationRound, now);

        await db.SaveChangesAsync(cancellationToken);
        return WebhookAck.Accepted();
    }
}
