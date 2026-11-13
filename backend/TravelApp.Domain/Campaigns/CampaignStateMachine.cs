using System.Collections.Frozen;
using TravelApp.Domain.Common;
using static TravelApp.Domain.Campaigns.CampaignStatus;

namespace TravelApp.Domain.Campaigns;

/// <summary>
/// Draft → Generating → AwaitingReview ⇄ Revising, with Generating/Revising → Failed → (retry)
/// Generating/Revising. Approval and publishing live on posts and publications, not here.
/// </summary>
public static class CampaignStateMachine
{
    private static readonly FrozenDictionary<CampaignStatus, CampaignStatus[]> Allowed =
        new Dictionary<CampaignStatus, CampaignStatus[]>
        {
            [Draft] = [Generating],
            [Generating] = [AwaitingReview, Failed],
            [Revising] = [AwaitingReview, Failed],
            [AwaitingReview] = [Revising],
            [Failed] = [Generating, Revising],
        }.ToFrozenDictionary();

    public static bool CanTransition(CampaignStatus from, CampaignStatus to) => Allowed[from].Contains(to);

    public static void EnsureCanTransition(CampaignStatus from, CampaignStatus to)
    {
        if (!CanTransition(from, to))
            throw new DomainException($"A campaign that is {from} cannot move to {to}.");
    }
}
