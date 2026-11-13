using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;
using TravelApp.Domain.Posts;

namespace TravelApp.Domain.Tests;

public sealed class CampaignTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);

    private static Campaign NewCampaign() => Campaign.Create(
        Guid.NewGuid(), Guid.NewGuid(), "7 Days in Bali", "Bali, Indonesia", 7, 899m, "usd",
        "Day 1: Arrival.", ["Volcano trek", " ", "Private villa"], null, Now);

    private static Campaign AwaitingReview()
    {
        var campaign = NewCampaign();
        campaign.StartGeneration(Now);
        campaign.CompleteRound(campaign.GenerationRound, Now);
        return campaign;
    }

    [Fact]
    public void Formats_default_to_reel_and_are_deduplicated_in_canonical_order()
    {
        Assert.Equal([PostFormat.Reel], NewCampaign().Formats);

        var campaign = Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "t", "d", 3, 100m, "USD", "i", [], null, Now,
            formats: [PostFormat.Story, PostFormat.Carousel, PostFormat.Story, PostFormat.ImagePost]);
        Assert.Equal([PostFormat.ImagePost, PostFormat.Carousel, PostFormat.Story], campaign.Formats);

        Assert.Throws<DomainException>(() => Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "t", "d", 3, 100m, "USD", "i", [], null, Now,
            formats: [(PostFormat)42]));
    }

    [Fact]
    public void Create_normalizes_input_and_starts_as_draft()
    {
        var campaign = NewCampaign();

        Assert.Equal(CampaignStatus.Draft, campaign.Status);
        Assert.Equal("USD", campaign.Currency);
        Assert.Equal(["Volcano trek", "Private villa"], campaign.Highlights);
        Assert.Equal(0, campaign.GenerationRound);
    }

    [Fact]
    public void Completing_the_round_moves_to_review()
    {
        var campaign = AwaitingReview();
        Assert.Equal(CampaignStatus.AwaitingReview, campaign.Status);
        Assert.False(campaign.IsGenerating);
    }

    [Fact]
    public void Results_from_a_superseded_round_are_rejected()
    {
        var campaign = NewCampaign();
        campaign.StartGeneration(Now);
        campaign.MarkGenerationFailed(1, "render failed", Now);
        campaign.RetryGeneration(Now); // round 2

        Assert.Throws<DomainException>(() => campaign.CompleteRound(1, Now));
        Assert.Equal(CampaignStatus.Generating, campaign.Status);
    }

    [Fact]
    public void Revision_is_only_possible_during_review()
    {
        // Regression: Failed → Revising is a legal transition (for retries), but not a revision request.
        var failed = NewCampaign();
        failed.StartGeneration(Now);
        failed.MarkGenerationFailed(1, "boom", Now);
        Assert.Throws<DomainException>(() => failed.RequestRevision("More sunsets", Now));

        var reviewing = AwaitingReview();
        reviewing.RequestRevision("More sunsets", Now);
        Assert.Equal(CampaignStatus.Revising, reviewing.Status);
        Assert.Equal(2, reviewing.GenerationRound);
        Assert.Equal(1, reviewing.RevisionCount);
    }

    [Fact]
    public void Retry_is_only_possible_after_a_failure()
    {
        Assert.Throws<DomainException>(() => AwaitingReview().RetryGeneration(Now));

        var revised = AwaitingReview();
        revised.RequestRevision("Shorter hook", Now);
        revised.MarkGenerationFailed(revised.GenerationRound, "boom", Now);
        revised.RetryGeneration(Now);
        Assert.Equal(CampaignStatus.Revising, revised.Status); // retries keep the revision context
    }

    [Fact]
    public void Review_can_always_lead_to_another_revision()
    {
        var campaign = AwaitingReview();
        campaign.RequestRevision("Round two", Now);
        campaign.CompleteRound(2, Now);
        campaign.RequestRevision("Round three", Now);
        Assert.Equal(3, campaign.GenerationRound);
    }
}
