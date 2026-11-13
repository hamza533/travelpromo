using TravelApp.Domain.Common;
using TravelApp.Domain.Posts;

namespace TravelApp.Domain.Tests;

public sealed class PublicationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);

    private static Publication Schedule(
        PublishPlatforms platforms = PublishPlatforms.Facebook | PublishPlatforms.Instagram,
        bool createAd = false,
        DateTimeOffset? at = null) =>
        Publication.Schedule(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), platforms, "Caption",
            createAd, createAd ? 10m : null, at ?? Now, Now);

    private static Publication Publishing()
    {
        var publication = Schedule();
        publication.BeginDispatch(Now);
        return publication;
    }

    [Fact]
    public void Scheduling_validates_targets_budget_and_time()
    {
        Assert.Throws<DomainException>(() => Schedule(PublishPlatforms.None));
        Assert.Throws<DomainException>(() =>
            Publication.Schedule(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PublishPlatforms.Facebook, "c", true, null, Now, Now));
        Assert.Throws<DomainException>(() => Schedule(at: Now.AddMinutes(-5)));

        Assert.False(Schedule(at: Now.AddHours(2)).IsDue(Now));
        Assert.True(Schedule(at: Now.AddHours(2)).IsDue(Now.AddHours(2)));
    }

    [Fact]
    public void A_dispatch_failure_is_retried_once_then_fails()
    {
        var publication = Publishing();

        publication.DispatchFailed("n8n down", Now);
        Assert.Equal(PublicationStatus.Scheduled, publication.Status);
        Assert.Equal(Now.AddMinutes(1), publication.ScheduledForUtc);

        publication.BeginDispatch(Now.AddMinutes(1));
        publication.DispatchFailed("n8n still down", Now.AddMinutes(1));
        Assert.Equal(PublicationStatus.Failed, publication.Status);
    }

    [Fact]
    public void Results_decide_published_partial_or_failed()
    {
        var ok = Publishing();
        ok.RecordResult("fb_1", "ig_1", null, null, Now);
        Assert.Equal(PublicationStatus.Published, ok.Status);

        var partial = Publishing();
        partial.RecordResult("fb_1", null, null, "Instagram: token expired", Now);
        Assert.Equal(PublicationStatus.PartiallyPublished, partial.Status);

        var failed = Publishing();
        failed.RecordResult(null, null, null, "Facebook: invalid token", Now);
        Assert.Equal(PublicationStatus.Failed, failed.Status);
    }

    [Fact]
    public void Retrying_a_partial_publish_only_redoes_what_failed()
    {
        var publication = Publishing();
        publication.RecordResult("fb_1", null, null, "Instagram: token expired", Now);

        publication.Retry(Now);

        Assert.Equal(PublicationStatus.Scheduled, publication.Status);
        Assert.Equal(PublishPlatforms.Instagram, publication.Platforms);
        Assert.Equal("fb_1", publication.FacebookPostId);
    }

    [Fact]
    public void Nothing_left_to_retry_is_refused()
    {
        var publication = Publishing();
        publication.RecordResult("fb_1", "ig_1", null, "Ads: budget too low", Now); // ads weren't requested
        Assert.Throws<DomainException>(() => publication.Retry(Now));
    }

    [Fact]
    public void Only_scheduled_publications_can_be_cancelled_or_dispatched()
    {
        var publishing = Publishing();
        Assert.Throws<DomainException>(() => publishing.Cancel(Now));
        Assert.Throws<DomainException>(() => publishing.BeginDispatch(Now)); // no double dispatch

        var scheduled = Schedule(at: Now.AddDays(1));
        scheduled.Cancel(Now);
        Assert.Equal(PublicationStatus.Cancelled, scheduled.Status);
        Assert.False(scheduled.IsActive);
    }

    [Fact]
    public void Only_waiting_publications_can_be_moved_within_the_window()
    {
        var scheduled = Schedule(at: Now.AddDays(1));
        scheduled.Reschedule(Now.AddDays(3), Now);
        Assert.Equal(Now.AddDays(3), scheduled.ScheduledForUtc);
        Assert.Equal(PublicationStatus.Scheduled, scheduled.Status);

        Assert.Throws<DomainException>(() => scheduled.Reschedule(Now.AddMinutes(-5), Now));
        Assert.Throws<DomainException>(() => scheduled.Reschedule(Now.AddDays(91), Now));
        Assert.Throws<DomainException>(() => Publishing().Reschedule(Now.AddDays(1), Now));
    }

    [Fact]
    public void A_silent_workflow_times_out()
    {
        var publication = Publishing();
        Assert.False(publication.HasTimedOut(Now.AddMinutes(10)));
        Assert.True(publication.HasTimedOut(Now.AddMinutes(31)));

        publication.TimeOut(Now.AddMinutes(31));
        Assert.Equal(PublicationStatus.Failed, publication.Status);
    }
}
