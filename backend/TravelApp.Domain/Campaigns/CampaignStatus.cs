namespace TravelApp.Domain.Campaigns;

public enum CampaignStatus
{
    /// <summary>Created, generation not yet requested.</summary>
    Draft,
    /// <summary>First round of AI copy + rendering in progress (n8n).</summary>
    Generating,
    /// <summary>The round's draft posts are ready for review.</summary>
    AwaitingReview,
    /// <summary>The client asked for changes; a new round is rendering.</summary>
    Revising,
    /// <summary>A generation round failed (n8n unreachable or render error). Can be retried.</summary>
    Failed,
}
