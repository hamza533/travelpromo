using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Domain.Media;
using TravelApp.Domain.Posts;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Domain.Campaigns;

namespace TravelApp.Application.Features.Campaigns;

/// <summary>
/// Sends the campaign's current generation round to n8n. Shared by Create, RequestRevision and
/// RetryGeneration. The campaign must already be saved in Generating/Revising so the n8n callback
/// always finds it in the right state.
/// </summary>
internal sealed class GenerationTrigger(
    IApplicationDbContext db,
    IWorkflowDispatcher dispatcher,
    IMediaStorage storage,
    StorageQuota quota,
    AiFootage aiFootage,
    TimeProvider time,
    ILogger<GenerationTrigger> logger)
{
    /// <summary>Call after the campaign entered Generating/Revising, before saving (see <see cref="AiFootage"/>).</summary>
    public Task ReserveAiClipsAsync(Campaign campaign, CancellationToken cancellationToken) =>
        aiFootage.ReserveForRoundAsync(campaign, cancellationToken);

    /// <summary>Concepts per round (Adventure, Luxury, Value).</summary>
    private const int Concepts = 3;

    public static long RoundEstimateBytes(IEnumerable<PostFormat> formats) =>
        Concepts * formats.Distinct().Sum(StorageEstimates.PostBytes);

    /// <summary>Scenes per video; "My media only" needs at least a few distinct photos or clips.</summary>
    public const int MinUserOnlyAssets = 3;
    /// <summary>Library candidates sent per round; the workflow ranks them against each scene.</summary>
    private const int MaxCandidates = 60;

    /// <summary>Call before changing campaign state: refuses the round when the agency is out of storage.</summary>
    public Task EnsureStorageForRoundAsync(Guid agencyId, IEnumerable<PostFormat> formats, CancellationToken cancellationToken) =>
        quota.EnsureCanStoreAsync(agencyId, RoundEstimateBytes(formats), cancellationToken);

    /// <summary>"My media only" needs enough ready photos/clips (among the pinned ones, if any were picked).</summary>
    public async Task EnsureSourcingAsync(Guid agencyId, SourcingMode mode, IReadOnlyCollection<Guid> pinned, CancellationToken cancellationToken, Guid? folderId = null)
    {
        if (mode == SourcingMode.AiGenerated)
        {
            await aiFootage.EnsureAllowedAsync(agencyId, cancellationToken);
            return;
        }
        if (mode != SourcingMode.UserOnly) return;
        var ready = ReadyAssets(agencyId, pinned, folderId);
        var count = await ready.CountAsync(cancellationToken);
        if (count < MinUserOnlyAssets)
            throw new ValidationException([new ValidationFailure("sourcingMode",
                $"“My media only” needs at least {MinUserOnlyAssets} ready photos or clips{(pinned.Count > 0 ? " among the ones you picked" : folderId is not null ? " in the chosen folder" : "")} (found {count}). Upload more, or choose Blend.")]);
    }

    /// <summary>"My media only" photo Reels need at least one ready photo among the chosen media.</summary>
    public async Task EnsureReelPhotosAsync(
        Guid agencyId, SourcingMode mode, ReelStyle style, IReadOnlyCollection<PostFormat> formats,
        IReadOnlyCollection<Guid> pinned, Guid? folderId, CancellationToken cancellationToken)
    {
        if (mode != SourcingMode.UserOnly || style != ReelStyle.Photos || !formats.Contains(PostFormat.Reel)) return;
        if (!await ReadyAssets(agencyId, pinned, folderId).AnyAsync(a => a.Type == MediaAssetType.Photo, cancellationToken))
            throw new ValidationException([new ValidationFailure("reelStyle",
                "Your chosen media has no photos. Choose Video clips or Best match for the Reels, or add photos.")]);
    }

    /// <summary>Ready library items: the picked ones if any, else the chosen folder's, else all.</summary>
    private IQueryable<MediaAsset> ReadyAssets(Guid agencyId, IReadOnlyCollection<Guid> pinned, Guid? folderId = null)
    {
        var query = db.MediaAssets.AsNoTracking().Where(a => a.AgencyId == agencyId && a.Status == MediaAssetStatus.Ready);
        if (pinned.Count == 0 && folderId is { } folder) query = query.Where(a => a.FolderId == folder);
        if (pinned.Count > 0)
        {
            var ids = pinned.ToList();
            query = query.Where(a => ids.Contains(a.Id));
        }
        return query;
    }

    private async Task<SourcingPayload> BuildSourcingAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        if (campaign.SourcingMode == SourcingMode.StockOnly)
            return new SourcingPayload(campaign.SourcingMode.ToString(), []);

        // AI footage: the candidates are this campaign's own earlier AI clips (reused on reruns).
        var candidates = campaign.SourcingMode == SourcingMode.AiGenerated
            ? db.MediaAssets.AsNoTracking().Where(a => a.AgencyId == campaign.AgencyId && a.GeneratedForCampaignId == campaign.Id && a.Status == MediaAssetStatus.Ready)
            : ReadyAssets(campaign.AgencyId, campaign.PinnedMediaAssetIds, campaign.SourceFolderId);
        var assets = await candidates
            .OrderByDescending(a => a.CreatedAt)
            .Take(MaxCandidates)
            .ToListAsync(cancellationToken);
        AiFootagePayload? ai = campaign.SourcingMode == SourcingMode.AiGenerated
            ? new AiFootagePayload(campaign.AiClipsReserved / AiFootage.Concepts, AiFootage.ClipSeconds, AiFootage.AspectRatio, AiFootage.Resolution)
            : null;
        var fileIds = assets.Select(a => a.FileId).ToList();
        var paths = await db.MediaFiles.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.RelativePath, cancellationToken);
        var folderIds = assets.Where(a => a.FolderId is not null).Select(a => a.FolderId!.Value).Distinct().ToList();
        var folderNames = await db.Folders.AsNoTracking().Where(f => folderIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Name, cancellationToken);

        return new SourcingPayload(campaign.SourcingMode.ToString(), [.. assets
            .Where(a => paths.ContainsKey(a.FileId))
            .Select(a => new UserMediaPayload(
                a.Id,
                a.Type == MediaAssetType.Video ? "video" : "image",
                storage.GetPublicUrl(paths[a.FileId]),
                a.Width, a.Height, a.DurationSeconds, a.Title, a.AllTags, a.AiDescription, a.Embedding,
                a.FolderId is { } f && folderNames.TryGetValue(f, out var folderName) ? folderName : null,
                MeaningfulFileName(a.OriginalFileName)))], ai,
            Chosen: campaign.SourcingMode != SourcingMode.AiGenerated && (campaign.PinnedMediaAssetIds.Count > 0 || campaign.SourceFolderId is not null));
    }

    /// <summary>
    /// The original file name as words ("attabad-lake_boat ride.jpg" → "attabad lake boat ride"), or null for
    /// camera and app names ("IMG_1234", "DSC0042", "PXL_2026…", "WhatsApp Image …") that say nothing about the shot.
    /// </summary>
    internal static string? MeaningfulFileName(string? fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName ?? string.Empty).ToLowerInvariant();
        // Words cameras and apps put in names; with the digits removed, what's left must describe the shot.
        var words = System.Text.RegularExpressions.Regex.Split(name, @"[^\p{L}\p{N}]+")
            .Where(w => w.Length > 0 && !w.All(char.IsDigit) && !CameraWords.Contains(w)
                        && !System.Text.RegularExpressions.Regex.IsMatch(w, @"^(img|dsc|dscn|pxl|vid|mvimg|gopr|dji)\d+$"))
            .ToList();
        var text = string.Join(' ', words);
        return text.Count(char.IsLetter) >= 3 ? text : null;
    }

    private static readonly HashSet<string> CameraWords =
    [
        "img", "dsc", "dscn", "dcim", "pxl", "mvimg", "vid", "mov", "gopr", "dji", "screenshot", "whatsapp", "signal",
        "image", "video", "photo", "pic", "at", "am", "pm", "copy", "edited", "final", "export", "untitled", "jpg", "jpeg",
    ];

    /// <summary>Agency tracks for this round: the chosen one, or (Auto) up to 20 to match moods from.</summary>
    private async Task<MusicPayload> BuildMusicAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        // A chosen track that was deleted since falls back to automatic music.
        var mode = campaign.MusicMode == MusicMode.Track && campaign.MusicTrackId is null ? MusicMode.Auto : campaign.MusicMode;
        if (mode == MusicMode.None || !campaign.Formats.Contains(PostFormat.Reel)) return new MusicPayload(mode.ToString(), []);

        var query = db.MusicTracks.AsNoTracking().Where(t => t.AgencyId == campaign.AgencyId);
        if (mode == MusicMode.Track) query = query.Where(t => t.Id == campaign.MusicTrackId);
        var tracks = await query.OrderByDescending(t => t.CreatedAt).Take(20).ToListAsync(cancellationToken);
        if (mode == MusicMode.Track && tracks.Count == 0) mode = MusicMode.Auto;

        var fileIds = tracks.Select(t => t.FileId).ToList();
        var paths = await db.MediaFiles.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.RelativePath, cancellationToken);
        return new MusicPayload(mode.ToString(), [.. tracks
            .Where(t => paths.ContainsKey(t.FileId))
            .Select(t => new MusicTrackPayload(t.Id, t.Title, t.Mood.ToString().ToLowerInvariant(), storage.GetPublicUrl(paths[t.FileId])))]);
    }

    /// <summary>Style guidance per requested format: the campaign's own sample, else the agency's (read ones only).</summary>
    private async Task<IReadOnlyList<SamplePayload>> BuildSamplesAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        var ownIds = campaign.SampleIds;
        var ready = await db.SamplePosts.AsNoTracking()
            .Where(s => s.AgencyId == campaign.AgencyId && s.Status == Domain.Samples.SampleStatus.Ready
                        && (ownIds.Contains(s.Id) || s.Scope == Domain.Samples.SampleScope.Agency))
            .ToListAsync(cancellationToken);
        return [.. campaign.Formats
            .Select(format => ready.FirstOrDefault(s => s.Format == format && ownIds.Contains(s.Id))
                              ?? ready.FirstOrDefault(s => s.Format == format && s.Scope == Domain.Samples.SampleScope.Agency))
            .OfType<Domain.Samples.SamplePost>()
            .Select(s => new SamplePayload(s.Format.ToString(), s.StyleNotes!, s.ExampleCaption,
                s.Pace?.ToString().ToLowerInvariant(), s.TextDensity?.ToString().ToLowerInvariant(), s.MusicMood))];
    }

    public async Task TriggerAsync(Campaign campaign)
    {
        // Deliberately not cancellable: once the round is persisted, abandoning the dispatch
        // halfway (client disconnect) would leave the campaign stuck in Generating.
        var cancellationToken = CancellationToken.None;

        var agency = await db.BrandKits.AsNoTracking()
            .Where(b => b.AgencyId == campaign.AgencyId)
            .Join(db.Agencies, b => b.AgencyId, a => a.Id, (b, a) => new { Kit = b, Agency = a })
            .SingleAsync(cancellationToken);
        var (kit, profile, preferences) = (agency.Kit, agency.Agency, agency.Agency.Preferences);
        // Built fresh from the stored file (the renderer maps public addresses onto the internal network).
        var logoUrl = await BrandKits.BrandLogo.RelativePathAsync(db, kit, cancellationToken) is { } logoPath ? storage.GetPublicUrl(logoPath) : null;

        var brandKit = new BrandKitPayload(
            profile.Name, logoUrl, kit.PrimaryColor, kit.SecondaryColor, kit.AccentColor, kit.FontFamily,
            profile.Tagline, profile.ContactPhone, profile.WhatsAppNumber, profile.Website);
        var contentPreferences = new ContentPreferencesPayload(
            preferences.CaptionLanguage, preferences.ToneOfVoice.ToString(), preferences.UseEmojis,
            preferences.DefaultHashtags, preferences.DefaultCallToAction);

        var request = new GenerationWorkflowRequest(
            campaign.Id,
            campaign.AgencyId,
            campaign.GenerationRound,
            campaign.Destination,
            new ItineraryPayload(
                campaign.Title,
                campaign.DurationDays,
                campaign.PriceFrom,
                campaign.Currency,
                campaign.Itinerary,
                campaign.Highlights,
                campaign.TargetAudience,
                campaign.PriceBasis.ToString()),
            brandKit,
            contentPreferences,
            campaign.RevisionCount > 0 ? campaign.RevisionNotes : null,
            await BuildSourcingAsync(campaign, cancellationToken),
            [.. campaign.Formats.Select(f => f.ToString())],
            await db.AgencyAiSettings.AsNoTracking().AnyAsync(s => s.AgencyId == campaign.AgencyId && s.UseForCopy, cancellationToken),
            await BuildMusicAsync(campaign, cancellationToken),
            await BuildSamplesAsync(campaign, cancellationToken),
            campaign.ReelStyle.ToString());

        try
        {
            await dispatcher.DispatchGenerationAsync(request, cancellationToken);
        }
        catch (UpstreamServiceException ex)
        {
            // The campaign itself was created fine; record the failure so the client can retry.
            logger.LogWarning(ex, "Generation dispatch failed for campaign {CampaignId} round {Round}", campaign.Id, campaign.GenerationRound);
            campaign.MarkGenerationFailed(campaign.GenerationRound, ex.Message, time.GetUtcNow());
            await aiFootage.SettleAsync(campaign, generated: 0, seconds: 0, cancellationToken); // nothing was made
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
