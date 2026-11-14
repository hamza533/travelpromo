using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Campaigns;

namespace TravelApp.Application.Features.Campaigns;

/// <summary>
/// A round whose workflow never reported back (a worker stopped mid-run, a crash) would show
/// "Generating" forever. After <see cref="Timeout"/> it's marked failed, so the agency can retry;
/// posts that already arrived one at a time stay. A late result for it is then ignored as usual.
/// Run by the background scheduler.
/// </summary>
public sealed record FailStaleGenerationsCommand : IRequest<int>;

internal sealed class FailStaleGenerationsHandler(IApplicationDbContext db, AiFootage aiFootage, TimeProvider time, ILogger<FailStaleGenerationsHandler> logger)
    : IRequestHandler<FailStaleGenerationsCommand, int>
{
    /// <summary>Well above a slow round (several video Reels queued behind other agencies' work).</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(60);

    public async Task<int> Handle(FailStaleGenerationsCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var cutoff = now - Timeout;
        var stale = await db.Campaigns
            .Where(c => (c.Status == CampaignStatus.Generating || c.Status == CampaignStatus.Revising) && c.UpdatedAt < cutoff)
            .Take(20)
            .ToListAsync(cancellationToken);
        foreach (var campaign in stale)
        {
            // Drafts that already arrived one at a time are reviewable: keep the round rather than fail it.
            var hasPosts = await db.Posts.AnyAsync(p => p.CampaignId == campaign.Id && p.GenerationRound == campaign.GenerationRound, cancellationToken);
            logger.LogWarning("Campaign {CampaignId} round {Round} never finished; {Outcome}", campaign.Id, campaign.GenerationRound, hasPosts ? "keeping the drafts that arrived" : "marking it failed");
            if (hasPosts) campaign.CompleteRound(campaign.GenerationRound, now);
            else campaign.MarkGenerationFailed(campaign.GenerationRound, "The round didn't finish in time.", now);
            // Unknown how many AI clips were made: release the reservation (a late report still saves made clips).
            await aiFootage.SettleAsync(campaign, generated: 0, seconds: 0, cancellationToken);
        }
        if (stale.Count > 0) await db.SaveChangesAsync(cancellationToken);
        return stale.Count;
    }
}
