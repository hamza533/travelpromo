using TravelApp.Domain.Agencies;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;
using TravelApp.Domain.Media;
using Xunit;

namespace TravelApp.Domain.Tests;

public sealed class AiVideoTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 6, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Usage_reserves_within_the_limit_and_refunds_unmade_clips()
    {
        var usage = AiVideoUsage.For(Guid.NewGuid(), AiVideoUsage.MonthOf(Now), Now);
        usage.Reserve(6, 10, Now);
        Assert.Equal(4, usage.Remaining(10));
        Assert.Throws<DomainException>(() => usage.Reserve(6, 10, Now));

        usage.Settle(reserved: 6, generated: 4, seconds: 20, Now);
        Assert.Equal(4, usage.ClipsUsed);
        Assert.Equal(4, usage.ClipsGenerated);
        Assert.Equal(20, usage.SecondsGenerated);
        Assert.Equal(6, usage.Remaining(10));
    }

    [Fact]
    public void Settle_never_counts_more_than_reserved()
    {
        var usage = AiVideoUsage.For(Guid.NewGuid(), new DateOnly(2026, 11, 17), Now);
        Assert.Equal(new DateOnly(2026, 11, 1), usage.Month);
        usage.Reserve(3, 30, Now);
        usage.Settle(3, 9, 15, Now);
        Assert.Equal(3, usage.ClipsUsed);
        Assert.Equal(3, usage.ClipsGenerated);
    }

    [Fact]
    public void Campaign_reservation_is_taken_once()
    {
        var campaign = Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "usd", "Day 1", [], null, Now,
            sourcingMode: SourcingMode.AiGenerated);
        Assert.Throws<DomainException>(() => campaign.ReserveAiClips(6, AiVideoUsage.MonthOf(Now))); // not generating yet

        campaign.StartGeneration(Now);
        campaign.ReserveAiClips(6, AiVideoUsage.MonthOf(Now));
        Assert.Throws<DomainException>(() => campaign.ReserveAiClips(3, AiVideoUsage.MonthOf(Now)));

        Assert.Equal((6, new DateOnly(2026, 11, 1)), campaign.TakeAiReservation());
        Assert.Null(campaign.TakeAiReservation());
    }

    [Fact]
    public void Stock_campaigns_cannot_reserve_clips()
    {
        var campaign = Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 500, "USD", "Day 1", [], null, Now);
        campaign.StartGeneration(Now);
        Assert.Throws<DomainException>(() => campaign.ReserveAiClips(3, AiVideoUsage.MonthOf(Now)));
    }

    [Fact]
    public void Generated_clip_is_ready_and_labelled()
    {
        var clip = MediaAsset.AiGenerated(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, "AI · Hunza · Adventure",
            ["Attabad Lake", "jeep safari"], "Cinematic vertical shot of Attabad Lake", 720, 1280, 5, Now);
        Assert.True(clip.IsReady);
        Assert.True(clip.IsAiGenerated);
        Assert.True(clip.IsPortrait);
        Assert.Equal(["ai generated", "attabad lake", "jeep safari"], clip.Tags);
    }

    [Fact]
    public void Price_basis_defaults_to_per_person_and_is_kept()
    {
        var tour = Tours.Tour.Create(Guid.NewGuid(), "Hunza", "Hunza", 5, 450, "usd", "Day 1", [], null, Now);
        Assert.Equal(Tours.PriceBasis.PerPerson, tour.PriceBasis);
        tour.Update("Hunza", "Hunza", 5, 1800, "USD", "Day 1", [], null, Now, Tours.PriceBasis.Total);
        Assert.Equal(Tours.PriceBasis.Total, tour.PriceBasis);
        Assert.Throws<DomainException>(() => tour.Update("Hunza", "Hunza", 5, 1800, "USD", "Day 1", [], null, Now, (Tours.PriceBasis)9));

        var campaign = Campaign.Create(Guid.NewGuid(), Guid.NewGuid(), "Hunza", "Hunza", 5, 1800, "USD", "Day 1", [], null, Now,
            priceBasis: Tours.PriceBasis.Total);
        Assert.Equal(Tours.PriceBasis.Total, campaign.PriceBasis);
    }

    [Fact]
    public void Preferences_validate_the_clip_limit()
    {
        var prefs = AgencyPreferences.CreateDefault();
        Assert.Equal(AgencyPreferences.DefaultMonthlyAiClipLimit, prefs.MonthlyAiClipLimit);
        Assert.Throws<DomainException>(() => prefs.Update("English", ToneOfVoice.Friendly, "USD", "UTC", [], "Book now", false, true, 9999));
        prefs.Update("English", ToneOfVoice.Friendly, "USD", "UTC", [], "Book now", false, true, 12);
        Assert.Equal(12, prefs.MonthlyAiClipLimit);
        prefs.Update("English", ToneOfVoice.Friendly, "USD", "UTC", [], "Book now", false, false);
        Assert.Equal(12, prefs.MonthlyAiClipLimit); // unchanged when not sent
    }
}
