using TravelApp.Domain.Common;

namespace TravelApp.Domain.Posts;

[Flags]
public enum PublishPlatforms
{
    None = 0,
    Facebook = 1,
    Instagram = 2,
}

/// <summary>What a paid ad is optimised for.</summary>
public enum AdGoal
{
    /// <summary>Show the post to as many people as possible.</summary>
    Reach,
    /// <summary>Click-to-WhatsApp: the ad's button opens a WhatsApp chat with the agency.</summary>
    WhatsAppChats,
}

public enum PublicationStatus
{
    /// <summary>Waiting for its time (or for the scheduler to pick up a "publish now").</summary>
    Scheduled,
    /// <summary>Handed to the publish workflow; waiting for Meta's result.</summary>
    Publishing,
    Published,
    /// <summary>Some platforms went live, others failed — retrying only redoes the failed ones.</summary>
    PartiallyPublished,
    Failed,
    Cancelled,
}

/// <summary>
/// A request to post a <see cref="Post"/> to a Meta account's platforms, now or at a set time.
/// A post can be published many times (re-posting, other Pages); each attempt is one publication.
/// </summary>
public sealed class Publication : Entity
{
    /// <summary>Dispatch attempts before giving up (n8n unreachable etc.).</summary>
    public const int MaxDispatchAttempts = 2;
    /// <summary>No result after this long means the workflow died without calling back.</summary>
    public static readonly TimeSpan ResultTimeout = TimeSpan.FromMinutes(30);
    /// <summary>How far ahead a post can be scheduled.</summary>
    public static readonly TimeSpan MaxScheduleAhead = TimeSpan.FromDays(90);

    private Publication() { }

    public Guid AgencyId { get; private set; }
    public Guid PostId { get; private set; }
    public Guid MetaAccountId { get; private set; }
    public PublishPlatforms Platforms { get; private set; }
    /// <summary>Exact text posted (caption + hashtags), frozen when scheduled.</summary>
    public string Caption { get; private set; } = null!;
    /// <summary>
    /// Instagram's text when it differs from <see cref="Caption"/> (Facebook): Instagram doesn't make
    /// links clickable, so it gets the WhatsApp number as plain text instead of a chat link. Null = same.
    /// </summary>
    public string? InstagramCaption { get; private set; }
    public bool CreateAd { get; private set; }
    /// <summary>In the ad account's billing currency.</summary>
    public decimal? DailyBudget { get; private set; }
    public AdGoal AdGoal { get; private set; }
    /// <summary>ISO 3166 codes of the markets the ad is shown in (empty when there's no ad).</summary>
    public List<string> AdCountries { get; private set; } = [];
    /// <summary>The ad's text when it differs from <see cref="Caption"/> (chat ads drop the WhatsApp link line). Null = same.</summary>
    public string? AdCaption { get; private set; }

    public DateTimeOffset ScheduledForUtc { get; private set; }
    public PublicationStatus Status { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }

    public string? FacebookPostId { get; private set; }
    public string? InstagramMediaId { get; private set; }
    public string? MetaAdId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? DispatchedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin) — guards against double dispatch.</summary>
    public uint Version { get; private set; }

    public static Publication Schedule(
        Guid agencyId,
        Guid postId,
        Guid metaAccountId,
        PublishPlatforms platforms,
        string caption,
        bool createAd,
        decimal? dailyBudget,
        DateTimeOffset scheduledForUtc,
        DateTimeOffset now,
        string? instagramCaption = null,
        AdGoal adGoal = AdGoal.Reach,
        IEnumerable<string>? adCountries = null,
        string? adCaption = null)
    {
        if (platforms == PublishPlatforms.None && !createAd)
            throw new DomainException("Choose at least one platform or a paid ad.");
        if (!Enum.IsDefined(adGoal))
            throw new DomainException("Choose what the ad should do.");
        var countries = (adCountries ?? []).Select(c => c.Trim().ToUpperInvariant()).Where(c => c.Length > 0).Distinct().ToList();
        if (countries.Any(c => c.Length != 2 || !c.All(char.IsAsciiLetterUpper)))
            throw new DomainException("Choose the ad's countries from the list.");
        if (countries.Count > 25)
            throw new DomainException("An ad can target at most 25 countries.");
        if (createAd && dailyBudget is not > 0)
            throw new DomainException("A daily budget above 0 is required for an ad.");
        if (scheduledForUtc < now.AddMinutes(-1))
            throw new DomainException("The scheduled time is in the past.");

        return new Publication
        {
            AgencyId = agencyId,
            PostId = postId,
            MetaAccountId = metaAccountId,
            Platforms = platforms,
            Caption = caption,
            InstagramCaption = instagramCaption is null || instagramCaption == caption ? null : instagramCaption,
            CreateAd = createAd,
            DailyBudget = createAd ? dailyBudget : null,
            AdGoal = createAd ? adGoal : AdGoal.Reach,
            AdCountries = createAd ? countries : [],
            AdCaption = !createAd || adCaption is null || adCaption == caption ? null : adCaption,
            ScheduledForUtc = scheduledForUtc < now ? now : scheduledForUtc,
            Status = PublicationStatus.Scheduled,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public bool IsDue(DateTimeOffset now) => Status == PublicationStatus.Scheduled && ScheduledForUtc <= now;

    public void BeginDispatch(DateTimeOffset now)
    {
        EnsureStatus(PublicationStatus.Scheduled, "dispatch");
        Status = PublicationStatus.Publishing;
        Attempts++;
        DispatchedAt = now;
        UpdatedAt = now;
    }

    /// <summary>The workflow couldn't be started; retry shortly, then give up.</summary>
    public void DispatchFailed(string error, DateTimeOffset now)
    {
        EnsureStatus(PublicationStatus.Publishing, "record a dispatch failure");
        LastError = error;
        UpdatedAt = now;
        if (Attempts < MaxDispatchAttempts)
        {
            Status = PublicationStatus.Scheduled;
            ScheduledForUtc = now.AddMinutes(1);
        }
        else
        {
            Status = PublicationStatus.Failed;
            CompletedAt = now;
        }
    }

    /// <summary>Meta's outcome, reported by the publish workflow.</summary>
    public void RecordResult(string? facebookPostId, string? instagramMediaId, string? metaAdId, string? error, DateTimeOffset now)
    {
        EnsureStatus(PublicationStatus.Publishing, "record a result");
        FacebookPostId = facebookPostId ?? FacebookPostId;
        InstagramMediaId = instagramMediaId ?? InstagramMediaId;
        MetaAdId = metaAdId ?? MetaAdId;
        LastError = error;
        Status = error is null
            ? PublicationStatus.Published
            : FacebookPostId is not null || InstagramMediaId is not null || MetaAdId is not null
                ? PublicationStatus.PartiallyPublished
                : PublicationStatus.Failed;
        CompletedAt = now;
        UpdatedAt = now;
    }

    public bool HasTimedOut(DateTimeOffset now) =>
        Status == PublicationStatus.Publishing && DispatchedAt is { } at && now - at > ResultTimeout;

    public void TimeOut(DateTimeOffset now)
    {
        EnsureStatus(PublicationStatus.Publishing, "time out");
        Status = PublicationStatus.Failed;
        LastError = "Publishing took too long and was stopped. Please try again.";
        CompletedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Moves a waiting publication to another time (e.g. dragged on the calendar).</summary>
    public void Reschedule(DateTimeOffset scheduledForUtc, DateTimeOffset now)
    {
        EnsureStatus(PublicationStatus.Scheduled, "reschedule");
        if (scheduledForUtc < now.AddMinutes(-1))
            throw new DomainException("The new time is in the past.");
        if (scheduledForUtc > now + MaxScheduleAhead)
            throw new DomainException("Posts can be scheduled up to 90 days ahead.");

        ScheduledForUtc = scheduledForUtc < now ? now : scheduledForUtc;
        // A dispatch failure left a retry counter and error; a deliberate move starts fresh.
        Attempts = 0;
        LastError = null;
        UpdatedAt = now;
    }

    public void Cancel(DateTimeOffset now)
    {
        EnsureStatus(PublicationStatus.Scheduled, "cancel");
        Status = PublicationStatus.Cancelled;
        CompletedAt = now;
        UpdatedAt = now;
    }

    /// <summary>
    /// Re-queues a failed publication now. Platforms (and the ad) that already went live are
    /// dropped, so a retry never posts the same video twice.
    /// </summary>
    public void Retry(DateTimeOffset now)
    {
        if (Status is not (PublicationStatus.Failed or PublicationStatus.PartiallyPublished))
            throw new DomainException("Only posts that failed to publish can be retried.");

        if (FacebookPostId is not null) Platforms &= ~PublishPlatforms.Facebook;
        if (InstagramMediaId is not null) Platforms &= ~PublishPlatforms.Instagram;
        if (MetaAdId is not null) CreateAd = false;
        if (Platforms == PublishPlatforms.None && !CreateAd)
            throw new DomainException("Everything in this publication already went live.");

        Status = PublicationStatus.Scheduled;
        ScheduledForUtc = now;
        Attempts = 0;
        LastError = null;
        CompletedAt = null;
        UpdatedAt = now;
    }

    public bool IsActive => Status is PublicationStatus.Scheduled or PublicationStatus.Publishing;

    private void EnsureStatus(PublicationStatus required, string action)
    {
        if (Status != required)
            throw new DomainException($"This post can't {action} right now. Reload the page to see its latest state.");
    }
}
