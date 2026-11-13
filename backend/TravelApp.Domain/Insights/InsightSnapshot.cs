using TravelApp.Domain.Common;

namespace TravelApp.Domain.Insights;

public enum InsightChannel
{
    Facebook,
    Instagram,
    Ad,
}

/// <summary>
/// Lifetime metrics of one published item (a Facebook post, an Instagram media, or a paid ad) as
/// of one day. One row per (publication, channel, day); daily activity is the difference between
/// consecutive days. Metrics Meta doesn't report for that item stay null.
/// </summary>
public sealed class InsightSnapshot : Entity
{
    private InsightSnapshot() { }

    public Guid AgencyId { get; private set; }
    public Guid PostId { get; private set; }
    public Guid PublicationId { get; private set; }
    public InsightChannel Channel { get; private set; }
    public string ExternalId { get; private set; } = null!;
    public DateOnly Date { get; private set; }

    public long? Reach { get; private set; }
    /// <summary>Impressions / views (Meta is moving organic metrics from "impressions" to "views").</summary>
    public long? Views { get; private set; }
    public long? VideoPlays { get; private set; }
    /// <summary>Reactions + comments + shares + saves.</summary>
    public long? Engagements { get; private set; }
    public long? Clicks { get; private set; }
    /// <summary>Ads only, in the ad account's currency.</summary>
    public decimal? Spend { get; private set; }
    public DateTimeOffset FetchedAt { get; private set; }

    public static InsightSnapshot Create(Guid agencyId, Guid postId, Guid publicationId, InsightChannel channel, string externalId, DateOnly date, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(externalId)) throw new DomainException("An external id is required.");
        return new InsightSnapshot
        {
            AgencyId = agencyId,
            PostId = postId,
            PublicationId = publicationId,
            Channel = channel,
            ExternalId = externalId,
            Date = date,
            FetchedAt = now,
        };
    }

    /// <summary>Today's numbers replace earlier ones of the same day; lifetime counters never go down.</summary>
    public void Update(long? reach, long? views, long? videoPlays, long? engagements, long? clicks, decimal? spend, DateTimeOffset now)
    {
        Reach = Max(Reach, reach);
        Views = Max(Views, views);
        VideoPlays = Max(VideoPlays, videoPlays);
        Engagements = Max(Engagements, engagements);
        Clicks = Max(Clicks, clicks);
        Spend = spend is null ? Spend : Math.Max(Spend ?? 0, spend.Value);
        FetchedAt = now;
    }

    private static long? Max(long? current, long? incoming) =>
        incoming is null ? current : Math.Max(current ?? 0, Math.Max(0, incoming.Value));
}

/// <summary>When an agency's insights were last pulled from Meta (drives "last updated" and refresh throttling).</summary>
public sealed class InsightsSyncState : Entity
{
    public static readonly TimeSpan MinRefreshInterval = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan AutoInterval = TimeSpan.FromHours(24);

    private InsightsSyncState() { }

    public Guid AgencyId { get; private set; }
    public DateTimeOffset? LastStartedAt { get; private set; }
    public DateTimeOffset? LastFinishedAt { get; private set; }
    public int ItemsSynced { get; private set; }
    public int ItemsFailed { get; private set; }
    public string? LastError { get; private set; }

    public static InsightsSyncState For(Guid agencyId) => new() { AgencyId = agencyId };

    public bool CanRefresh(DateTimeOffset now) => LastStartedAt is not { } started || now - started >= MinRefreshInterval;

    public bool IsDue(DateTimeOffset now) => LastStartedAt is not { } started || now - started >= AutoInterval;

    public void Start(DateTimeOffset now)
    {
        if (!CanRefresh(now)) throw new DomainException("Insights were refreshed a moment ago. Try again in a few minutes.");
        LastStartedAt = now;
    }

    public void Finish(int synced, int failed, string? firstError, DateTimeOffset now)
    {
        LastFinishedAt = now;
        ItemsSynced = synced;
        ItemsFailed = failed;
        LastError = firstError is { Length: > 500 } e ? e[..500] : firstError;
    }
}
