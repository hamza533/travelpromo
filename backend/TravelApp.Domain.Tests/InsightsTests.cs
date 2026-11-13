using TravelApp.Domain.Common;
using TravelApp.Domain.Insights;

namespace TravelApp.Domain.Tests;

public sealed class InsightsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);

    private static PaidAd SyncedAd()
    {
        var ad = PaidAd.FromPublication(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "ad_1", 5m, Now);
        ad.ApplySync("set_1", "cmp_1", "paused", 5m, "PKR", null, Now);
        return ad;
    }

    [Fact]
    public void New_ads_start_paused_and_need_a_sync_before_changes()
    {
        var ad = PaidAd.FromPublication(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "ad_1", 5m, Now);
        Assert.Equal(PaidAd.Paused, ad.Status);
        Assert.False(ad.IsActive);
        Assert.False(ad.IsManageable);
        Assert.Throws<DomainException>(() => ad.ChangeStatus(true, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Status_budget_and_end_date_changes_are_audited()
    {
        var ad = SyncedAd();
        var user = Guid.NewGuid();

        var activated = ad.ChangeStatus(true, user, Now);
        Assert.True(ad.IsActive);
        Assert.Equal(AdChangeAction.Activated, activated.Action);
        Assert.Equal("PAUSED → ACTIVE", activated.Detail);

        Assert.Equal("5 → 12.5 PKR", ad.ChangeBudget(12.5m, user, Now).Detail);
        Assert.Throws<DomainException>(() => ad.ChangeBudget(0, user, Now));

        Assert.Throws<DomainException>(() => ad.ChangeEndTime(Now.AddDays(-1), user, Now));
        Assert.Equal("no end date → 2026-11-20", ad.ChangeEndTime(Now.AddDays(15), user, Now).Detail);
    }

    [Fact]
    public void Ads_without_a_known_currency_cannot_be_managed()
    {
        var ad = PaidAd.FromPublication(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "ad_1", 5m, Now);
        ad.ApplySync("set_1", "cmp_1", "PAUSED", null, null, null, Now);
        Assert.False(ad.IsManageable); // a budget couldn't be converted to Meta's minor units
        Assert.Throws<DomainException>(() => ad.ChangeBudget(10, Guid.NewGuid(), Now));
        ad.ApplySync(null, null, "PAUSED", 5m, "JPY", null, Now);
        Assert.True(ad.IsManageable);
    }

    [Fact]
    public void Deleted_ads_cannot_be_managed()
    {
        var ad = SyncedAd();
        ad.ApplySync(null, null, "DELETED", null, null, null, Now);
        Assert.False(ad.IsManageable);
    }

    [Fact]
    public void Snapshots_keep_lifetime_counters_monotonic()
    {
        var snapshot = InsightSnapshot.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), InsightChannel.Facebook, "123_456", new DateOnly(2026, 11, 5), Now);
        snapshot.Update(100, 250, null, 12, 4, null, Now);
        snapshot.Update(90, null, 30, 15, -1, null, Now); // a smaller reach or a negative glitch never lowers a lifetime total

        Assert.Equal(100, snapshot.Reach);
        Assert.Equal(250, snapshot.Views);
        Assert.Equal(30, snapshot.VideoPlays);
        Assert.Equal(15, snapshot.Engagements);
        Assert.Equal(4, snapshot.Clicks);
        Assert.Null(snapshot.Spend);
    }

    [Fact]
    public void Manual_refreshes_are_throttled()
    {
        var state = InsightsSyncState.For(Guid.NewGuid());
        Assert.True(state.IsDue(Now));
        state.Start(Now);
        Assert.Throws<DomainException>(() => state.Start(Now.AddMinutes(5)));
        state.Start(Now.AddMinutes(11));
        Assert.False(state.IsDue(Now.AddHours(2)));
        Assert.True(state.IsDue(Now.AddHours(25)));
    }
}
