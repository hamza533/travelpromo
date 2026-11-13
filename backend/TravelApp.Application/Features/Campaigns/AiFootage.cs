using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Media;

namespace TravelApp.Application.Features.Campaigns;

/// <summary>
/// Paid AI footage (Gemini Omni Flash via n8n): opt-in check, reserving clips against the monthly
/// allowance before a round starts, and settling what was actually made when the round reports back.
/// </summary>
internal sealed class AiFootage(IApplicationDbContext db, TimeProvider time)
{
    public const int Concepts = 3;
    /// <summary>New clips per concept: they open the video; stock fills the rest.</summary>
    public const int MaxClipsPerConcept = 2;
    /// <summary>Omni's minimum is 3 s; 5 s gives the edit room to cut.</summary>
    public const int ClipSeconds = 5;
    public const string AspectRatio = "9:16";
    public const string Resolution = "720p";
    /// <summary>gemini-omni-1.2-flash list price at 720p, Nov 2026 (shown as an estimate only; check Google's pricing page).</summary>
    public const decimal PricePerSecondUsd = 0.07m;
    /// <summary>A rerun (revision/retry) reuses the campaign's clips instead of paying again when it has this many.</summary>
    public const int MinReusableClips = Concepts;

    public static int MaxClipsPerRound => Concepts * MaxClipsPerConcept;

    public static decimal EstimateUsd(int clips) => clips * ClipSeconds * PricePerSecondUsd;

    /// <summary>
    /// Clips a new round reserves given what's left this month: up to <see cref="MaxClipsPerConcept"/>
    /// per concept, the same number for every concept, 0 when not even one each fits.
    /// </summary>
    public static int ClipsForRound(int remaining) => Math.Min(MaxClipsPerConcept, Math.Max(0, remaining) / Concepts) * Concepts;

    public async Task EnsureAllowedAsync(Guid agencyId, CancellationToken cancellationToken)
    {
        var allowed = await db.Agencies.Where(a => a.Id == agencyId).Select(a => a.Preferences.AllowGenerativeVideo).SingleAsync(cancellationToken);
        if (!allowed)
            throw new ValidationException([new ValidationFailure("sourcingMode",
                "AI-generated footage is switched off. Turn it on (and set a monthly limit) in Settings → Preferences.")]);
    }

    public async Task<AiVideoUsage> UsageAsync(Guid agencyId, DateOnly month, CancellationToken cancellationToken)
    {
        var usage = await db.AiVideoUsages.SingleOrDefaultAsync(u => u.AgencyId == agencyId && u.Month == month, cancellationToken);
        if (usage is not null) return usage;

        // Two generations starting a new month at once both get here: insert-if-missing, then load.
        // (Concurrent reservations on the loaded row are caught by its xmin token → 409 "try again".)
        var blank = AiVideoUsage.For(agencyId, month, time.GetUtcNow());
        await db.EnsureAiVideoUsageAsync(blank, cancellationToken);
        return await db.AiVideoUsages.SingleAsync(u => u.AgencyId == agencyId && u.Month == blank.Month, cancellationToken);
    }

    private Task<int> ReusableClipCountAsync(Campaign campaign, CancellationToken cancellationToken) =>
        db.MediaAssets.CountAsync(a => a.AgencyId == campaign.AgencyId && a.GeneratedForCampaignId == campaign.Id && a.Status == MediaAssetStatus.Ready, cancellationToken);

    /// <summary>
    /// Call after the campaign moved into Generating/Revising and before saving: reserves this
    /// round's clips, or none when earlier clips can be reused. Throws (nothing saved) when the
    /// month's allowance can't cover at least one clip per concept.
    /// </summary>
    public async Task<AiFootagePayload?> ReserveForRoundAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        if (campaign.SourcingMode != SourcingMode.AiGenerated) return null;
        await EnsureAllowedAsync(campaign.AgencyId, cancellationToken);
        var now = time.GetUtcNow();

        // A previous round that never reported back: assume its clips were made (never under-count spend).
        if (campaign.TakeAiReservation() is { } stale)
            (await UsageAsync(campaign.AgencyId, stale.Month, cancellationToken)).Settle(stale.Clips, stale.Clips, 0, now);

        if (await ReusableClipCountAsync(campaign, cancellationToken) >= MinReusableClips)
            return new AiFootagePayload(0, ClipSeconds, AspectRatio, Resolution);

        var limit = await db.Agencies.Where(a => a.Id == campaign.AgencyId).Select(a => a.Preferences.MonthlyAiClipLimit).SingleAsync(cancellationToken);
        var month = AiVideoUsage.MonthOf(now);
        var usage = await UsageAsync(campaign.AgencyId, month, cancellationToken);
        var clips = ClipsForRound(usage.Remaining(limit));
        if (clips == 0)
            throw new ValidationException([new ValidationFailure("sourcingMode",
                $"This month's AI clip allowance is used up ({usage.ClipsUsed} of {limit}). Pick another footage option, or raise the limit in Settings → Preferences.")]);

        usage.Reserve(clips, limit, now);
        campaign.ReserveAiClips(clips, month);
        return new AiFootagePayload(clips / Concepts, ClipSeconds, AspectRatio, Resolution);
    }

    /// <summary>Settles the round's reservation (made clips stay counted, the rest is released).</summary>
    public async Task SettleAsync(Campaign campaign, int generated, int seconds, CancellationToken cancellationToken)
    {
        if (campaign.TakeAiReservation() is not { } reservation) return;
        (await UsageAsync(campaign.AgencyId, reservation.Month, cancellationToken)).Settle(reservation.Clips, generated, seconds, time.GetUtcNow());
    }
}
