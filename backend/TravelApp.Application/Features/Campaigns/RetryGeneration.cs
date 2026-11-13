using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Campaigns;

namespace TravelApp.Application.Features.Campaigns;

/// <summary>Re-dispatches a Failed campaign as a fresh round (same itinerary and revision notes).</summary>
public sealed record RetryGenerationCommand(Guid CampaignId) : IRequest<CampaignStatusResponse>;

internal sealed class RetryGenerationHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    GenerationTrigger generation,
    TimeProvider time) : IRequestHandler<RetryGenerationCommand, CampaignStatusResponse>
{
    public async Task<CampaignStatusResponse> Handle(RetryGenerationCommand request, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .SingleOrDefaultAsync(c => c.Id == request.CampaignId && c.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Campaign), request.CampaignId);

        await generation.EnsureStorageForRoundAsync(campaign.AgencyId, campaign.Formats, cancellationToken);
        campaign.RetryGeneration(time.GetUtcNow());
        await generation.ReserveAiClipsAsync(campaign, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        await generation.TriggerAsync(campaign);
        return CampaignStatusResponse.From(campaign);
    }
}
