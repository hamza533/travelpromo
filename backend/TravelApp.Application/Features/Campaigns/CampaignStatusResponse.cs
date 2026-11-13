using TravelApp.Application.Common;
using TravelApp.Domain.Campaigns;

namespace TravelApp.Application.Features.Campaigns;

/// <summary>Returned (202 Accepted) by every command that kicks off asynchronous work.</summary>
public sealed record CampaignStatusResponse(Guid Id, CampaignStatus Status, int GenerationRound, string? LastError)
{
    public static CampaignStatusResponse From(Campaign campaign) =>
        new(campaign.Id, campaign.Status, campaign.GenerationRound, FriendlyErrors.For(campaign.LastError, ErrorArea.Generation));
}
