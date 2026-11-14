using TravelApp.Application.Common;
using TravelApp.Domain.Tours;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Features.Posts;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Campaigns;

public sealed record CampaignDto(
    Guid Id,
    string Title,
    string Destination,
    int DurationDays,
    decimal PriceFrom,
    string Currency,
    PriceBasis PriceBasis,
    string Itinerary,
    IReadOnlyList<string> Highlights,
    string? TargetAudience,
    Guid? TourId,
    SourcingMode SourcingMode,
    IReadOnlyList<Guid> PinnedMediaAssetIds,
    IReadOnlyList<PostFormat> Formats,
    MusicMode MusicMode,
    Guid? MusicTrackId,
    IReadOnlyList<Guid> SampleIds,
    ReelStyle ReelStyle,
    Guid? SourceFolderId,
    CampaignStatus Status,
    int GenerationRound,
    int RevisionCount,
    string? RevisionNotes,
    string? LastError,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    // Posts of the current round (drafts and already-saved ones) — what the review screen shows.
    IReadOnlyList<PostDto> Posts);

/// <summary>Polled by the review screen while the campaign is Generating/Revising.</summary>
public sealed record GetCampaignQuery(Guid CampaignId) : IRequest<CampaignDto>;

internal sealed class GetCampaignHandler(IApplicationDbContext db, ICurrentUser currentUser, PostReader reader)
    : IRequestHandler<GetCampaignQuery, CampaignDto>
{
    public async Task<CampaignDto> Handle(GetCampaignQuery request, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.CampaignId && c.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Campaign), request.CampaignId);

        var posts = await db.Posts.AsNoTracking()
            .Where(p => p.CampaignId == campaign.Id && p.GenerationRound == campaign.GenerationRound)
            .OrderBy(p => p.Format).ThenBy(p => p.Concept)
            .ToListAsync(cancellationToken);

        return new CampaignDto(
            campaign.Id,
            campaign.Title,
            campaign.Destination,
            campaign.DurationDays,
            campaign.PriceFrom,
            campaign.Currency,
            campaign.PriceBasis,
            campaign.Itinerary,
            campaign.Highlights,
            campaign.TargetAudience,
            campaign.TourId,
            campaign.SourcingMode,
            campaign.PinnedMediaAssetIds,
            campaign.Formats,
            campaign.MusicMode,
            campaign.MusicTrackId,
            campaign.SampleIds,
            campaign.ReelStyle,
            campaign.SourceFolderId,
            campaign.Status,
            campaign.GenerationRound,
            campaign.RevisionCount,
            campaign.RevisionNotes,
            FriendlyErrors.For(campaign.LastError, ErrorArea.Generation),
            campaign.CreatedAt,
            campaign.UpdatedAt,
            await reader.ToDtosAsync(posts, cancellationToken));
    }
}
