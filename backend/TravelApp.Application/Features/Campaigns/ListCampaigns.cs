using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Campaigns;

namespace TravelApp.Application.Features.Campaigns;

public sealed record CampaignSummaryDto(
    Guid Id,
    string Title,
    string Destination,
    CampaignStatus Status,
    int GenerationRound,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ListCampaignsQuery(CampaignStatus? Status) : IRequest<IReadOnlyList<CampaignSummaryDto>>;

internal sealed class ListCampaignsHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<ListCampaignsQuery, IReadOnlyList<CampaignSummaryDto>>
{
    private const int MaxResults = 100;

    public async Task<IReadOnlyList<CampaignSummaryDto>> Handle(ListCampaignsQuery request, CancellationToken cancellationToken)
    {
        var query = db.Campaigns.AsNoTracking().Where(c => c.AgencyId == currentUser.AgencyId);
        if (request.Status is { } status)
            query = query.Where(c => c.Status == status);

        return await query
            .OrderByDescending(c => c.CreatedAt)
            .Take(MaxResults)
            .Select(c => new CampaignSummaryDto(c.Id, c.Title, c.Destination, c.Status, c.GenerationRound, c.CreatedAt, c.UpdatedAt))
            .ToListAsync(cancellationToken);
    }
}
