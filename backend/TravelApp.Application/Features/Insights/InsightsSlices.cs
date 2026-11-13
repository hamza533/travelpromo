using TravelApp.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Insights;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Insights;

public sealed record InsightsStatusDto(DateTimeOffset? LastFinishedAt, int ItemsSynced, int ItemsFailed, string? LastError, bool CanRefresh, bool MetaConfigured);

public sealed record MetricTotals(long Reach, long Views, long VideoPlays, long Engagements, long Clicks, decimal Spend);

public sealed record DailyMetrics(DateOnly Date, long Reach, long Views, long Engagements, long Clicks, decimal Spend);

public sealed record ChannelMetrics(InsightChannel Channel, long Reach, long Views, long Engagements, long Clicks, decimal Spend);

public sealed record TopPostDto(Guid PostId, string Headline, PostFormat Format, string? ThumbnailUrl, long Reach, long Views, long Engagements, long Clicks, IReadOnlyList<InsightChannel> Channels);

public sealed record AnalyticsDto(
    int Days,
    MetricTotals Totals,
    MetricTotals PreviousTotals,
    int PostsPublished,
    IReadOnlyList<DailyMetrics> Daily,
    IReadOnlyList<ChannelMetrics> Channels,
    IReadOnlyList<TopPostDto> TopPosts,
    InsightsStatusDto Status);

internal static class InsightsMath
{
    private sealed record Point(DateOnly Date, long Reach, long Views, long VideoPlays, long Engagements, long Clicks, decimal Spend);

    /// <summary>
    /// Turns lifetime snapshots into per-day activity: each day's value minus the item's previous
    /// snapshot. An item's first snapshot counts in full on its day (first time we measured it).
    /// </summary>
    public static IEnumerable<(InsightSnapshot Snapshot, long Reach, long Views, long VideoPlays, long Engagements, long Clicks, decimal Spend)> Deltas(IEnumerable<InsightSnapshot> snapshots)
    {
        foreach (var series in snapshots.GroupBy(s => (s.PublicationId, s.Channel)))
        {
            Point? previous = null;
            foreach (var s in series.OrderBy(s => s.Date))
            {
                var current = new Point(s.Date, s.Reach ?? 0, s.Views ?? 0, s.VideoPlays ?? 0, s.Engagements ?? 0, s.Clicks ?? 0, s.Spend ?? 0);
                yield return (s,
                    Math.Max(0, current.Reach - (previous?.Reach ?? 0)),
                    Math.Max(0, current.Views - (previous?.Views ?? 0)),
                    Math.Max(0, current.VideoPlays - (previous?.VideoPlays ?? 0)),
                    Math.Max(0, current.Engagements - (previous?.Engagements ?? 0)),
                    Math.Max(0, current.Clicks - (previous?.Clicks ?? 0)),
                    Math.Max(0, current.Spend - (previous?.Spend ?? 0)));
                previous = current;
            }
        }
    }
}

// ── Dashboard ─────────────────────────────────────────────────────────────────

public sealed record GetAnalyticsQuery(int Days = 30) : IRequest<AnalyticsDto>;

internal sealed class GetAnalyticsHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, IMetaGraphClient graph, TimeProvider time)
    : IRequestHandler<GetAnalyticsQuery, AnalyticsDto>
{
    public async Task<AnalyticsDto> Handle(GetAnalyticsQuery request, CancellationToken cancellationToken)
    {
        var days = Math.Clamp(request.Days, 7, 90);
        var agencyId = currentUser.AgencyId;
        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var from = today.AddDays(-(days - 1));
        var previousFrom = from.AddDays(-days);

        // Everything from the previous period on (deltas need the snapshot before each day).
        var snapshots = await db.InsightSnapshots.AsNoTracking()
            .Where(s => s.AgencyId == agencyId && s.Date >= previousFrom.AddDays(-1))
            .ToListAsync(cancellationToken);
        var deltas = InsightsMath.Deltas(snapshots).ToList();

        MetricTotals Sum(DateOnly start, DateOnly end)
        {
            var range = deltas.Where(d => d.Snapshot.Date >= start && d.Snapshot.Date <= end).ToList();
            return new MetricTotals(range.Sum(d => d.Reach), range.Sum(d => d.Views), range.Sum(d => d.VideoPlays), range.Sum(d => d.Engagements),
                range.Sum(d => d.Clicks), range.Sum(d => d.Spend));
        }

        var byDate = deltas.ToLookup(d => d.Snapshot.Date); // one pass, not one scan per day
        var daily = Enumerable.Range(0, days).Select(i => from.AddDays(i)).Select(date =>
        {
            var day = byDate[date];
            return new DailyMetrics(date, day.Sum(d => d.Reach), day.Sum(d => d.Views), day.Sum(d => d.Engagements), day.Sum(d => d.Clicks), day.Sum(d => d.Spend));
        }).ToList();

        var channels = deltas.Where(d => d.Snapshot.Date >= from)
            .GroupBy(d => d.Snapshot.Channel)
            .Select(g => new ChannelMetrics(g.Key, g.Sum(d => d.Reach), g.Sum(d => d.Views), g.Sum(d => d.Engagements), g.Sum(d => d.Clicks), g.Sum(d => d.Spend)))
            .OrderBy(c => c.Channel)
            .ToList();

        // Top posts by their latest lifetime numbers across channels.
        var latest = snapshots.GroupBy(s => (s.PublicationId, s.Channel)).Select(g => g.OrderBy(s => s.Date).Last()).ToList();
        var byPost = latest.GroupBy(s => s.PostId)
            .Select(g => new { PostId = g.Key, Reach = g.Sum(s => s.Reach ?? 0), Views = g.Sum(s => s.Views ?? 0), Engagements = g.Sum(s => s.Engagements ?? 0), Clicks = g.Sum(s => s.Clicks ?? 0), Channels = g.Select(s => s.Channel).Distinct().Order().ToList() })
            .OrderByDescending(x => x.Reach).ThenByDescending(x => x.Engagements)
            .Take(10)
            .ToList();
        var postIds = byPost.Select(x => x.PostId).ToList();
        var posts = await db.Posts.AsNoTracking().Where(p => postIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        var thumbIds = posts.Values.Select(p => p.Assets.OrderBy(a => a.Role == PostAssetRole.Thumbnail ? 0 : 1).ThenBy(a => a.Order).FirstOrDefault(a => a.Role != PostAssetRole.Video)?.MediaFileId)
            .Where(id => id is not null).Select(id => id!.Value).ToList();
        var thumbs = await db.MediaFiles.AsNoTracking().Where(f => thumbIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.RelativePath, cancellationToken);

        var top = byPost.Where(x => posts.ContainsKey(x.PostId)).Select(x =>
        {
            var post = posts[x.PostId];
            var thumb = post.Assets.OrderBy(a => a.Role == PostAssetRole.Thumbnail ? 0 : 1).ThenBy(a => a.Order).FirstOrDefault(a => a.Role != PostAssetRole.Video);
            var url = thumb?.MediaFileId is { } id && thumbs.TryGetValue(id, out var path) ? storage.GetAppUrl(path) : thumb?.ExternalUrl;
            return new TopPostDto(post.Id, post.Headline, post.Format, url, x.Reach, x.Views, x.Engagements, x.Clicks, x.Channels);
        }).ToList();

        var published = await db.Publications.CountAsync(p => p.AgencyId == agencyId
            && (p.Status == PublicationStatus.Published || p.Status == PublicationStatus.PartiallyPublished)
            && p.CompletedAt >= new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), cancellationToken);

        return new AnalyticsDto(days, Sum(from, today), Sum(previousFrom, from.AddDays(-1)), published, daily, channels, top,
            await InsightsStatus.ForAsync(db, graph, agencyId, now, cancellationToken));
    }
}

internal static class InsightsStatus
{
    public static async Task<InsightsStatusDto> ForAsync(IApplicationDbContext db, IMetaGraphClient graph, Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var state = await db.InsightsSyncStates.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == agencyId, cancellationToken);
        return new InsightsStatusDto(state?.LastFinishedAt, state?.ItemsSynced ?? 0, state?.ItemsFailed ?? 0, FriendlyErrors.For(state?.LastError, ErrorArea.Insights), state?.CanRefresh(now) ?? true, graph.IsConfigured);
    }
}

// ── Per-post insights (library detail, calendar) ──────────────────────────────

public sealed record PostChannelInsights(Guid PublicationId, InsightChannel Channel, string PageName, DateOnly AsOf, long? Reach, long? Views, long? VideoPlays, long? Engagements, long? Clicks, decimal? Spend);

public sealed record GetPostInsightsQuery(Guid PostId) : IRequest<IReadOnlyList<PostChannelInsights>>;

internal sealed class GetPostInsightsHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetPostInsightsQuery, IReadOnlyList<PostChannelInsights>>
{
    public async Task<IReadOnlyList<PostChannelInsights>> Handle(GetPostInsightsQuery request, CancellationToken cancellationToken)
    {
        var rows = await db.InsightSnapshots.AsNoTracking()
            .Where(s => s.AgencyId == currentUser.AgencyId && s.PostId == request.PostId)
            .Join(db.Publications, s => s.PublicationId, p => p.Id, (s, p) => new { Snapshot = s, p.MetaAccountId })
            .Join(db.MetaAccounts, x => x.MetaAccountId, m => m.Id, (x, m) => new { x.Snapshot, m.PageName })
            .ToListAsync(cancellationToken);
        return [.. rows.GroupBy(r => (r.Snapshot.PublicationId, r.Snapshot.Channel))
            .Select(g => g.OrderBy(r => r.Snapshot.Date).Last())
            .Select(r => new PostChannelInsights(r.Snapshot.PublicationId, r.Snapshot.Channel, r.PageName, r.Snapshot.Date,
                r.Snapshot.Reach, r.Snapshot.Views, r.Snapshot.VideoPlays, r.Snapshot.Engagements, r.Snapshot.Clicks, r.Snapshot.Spend))
            .OrderBy(x => x.Channel)];
    }
}

/// <summary>Latest reach and engagement per publication (summed across its channels), for calendar chips.</summary>
public sealed record PublicationReach(Guid PublicationId, long Reach, long Engagements);

public sealed record GetPublicationReachQuery : IRequest<IReadOnlyList<PublicationReach>>;

internal sealed class GetPublicationReachHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetPublicationReachQuery, IReadOnlyList<PublicationReach>>
{
    public async Task<IReadOnlyList<PublicationReach>> Handle(GetPublicationReachQuery request, CancellationToken cancellationToken)
    {
        var since = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).AddDays(-120);
        var rows = await db.InsightSnapshots.AsNoTracking()
            .Where(s => s.AgencyId == currentUser.AgencyId && s.Date >= since)
            .Select(s => new { s.PublicationId, s.Channel, s.Date, s.Reach, s.Engagements })
            .ToListAsync(cancellationToken);
        var latest = rows.GroupBy(s => (s.PublicationId, s.Channel)).Select(g => g.MaxBy(s => s.Date)!);
        return [.. latest.GroupBy(x => x.PublicationId).Select(g => new PublicationReach(g.Key, g.Sum(x => x.Reach ?? 0), g.Sum(x => x.Engagements ?? 0)))];
    }
}

// ── Sync ──────────────────────────────────────────────────────────────────────

/// <summary>"Refresh now" on the dashboard (throttled to every 10 minutes per agency).</summary>
public sealed record RefreshInsightsCommand : IRequest<InsightsStatusDto>;

internal sealed class RefreshInsightsHandler(IApplicationDbContext db, ICurrentUser currentUser, InsightsSyncer syncer, IMetaGraphClient graph, TimeProvider time, ILogger<RefreshInsightsHandler> logger)
    : IRequestHandler<RefreshInsightsCommand, InsightsStatusDto>
{
    public async Task<InsightsStatusDto> Handle(RefreshInsightsCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        await InsightsRuns.RunAsync(db, syncer, agencyId, time, force: true, logger, cancellationToken);
        return await InsightsStatus.ForAsync(db, graph, agencyId, time.GetUtcNow(), cancellationToken);
    }
}

/// <summary>Scheduler, step 1: agencies with published posts (each is then synced in its own scope).</summary>
public sealed record GetInsightsAgenciesQuery : IRequest<IReadOnlyList<Guid>>;

internal sealed class GetInsightsAgenciesHandler(IApplicationDbContext db) : IRequestHandler<GetInsightsAgenciesQuery, IReadOnlyList<Guid>>
{
    public async Task<IReadOnlyList<Guid>> Handle(GetInsightsAgenciesQuery request, CancellationToken cancellationToken) =>
        await db.Publications
            .Where(p => p.Status == PublicationStatus.Published || p.Status == PublicationStatus.PartiallyPublished)
            .Select(p => p.AgencyId).Distinct().ToListAsync(cancellationToken);
}

/// <summary>
/// Scheduler, step 2: the daily sync of one agency, if due. Sent in a fresh DI scope per agency so a
/// failed save can never leave tracked changes behind for the next agency's sync.
/// </summary>
public sealed record SyncAgencyInsightsCommand(Guid AgencyId) : IRequest<bool>;

internal sealed class SyncAgencyInsightsHandler(IApplicationDbContext db, InsightsSyncer syncer, TimeProvider time, ILogger<SyncAgencyInsightsHandler> logger)
    : IRequestHandler<SyncAgencyInsightsCommand, bool>
{
    public Task<bool> Handle(SyncAgencyInsightsCommand request, CancellationToken cancellationToken) =>
        InsightsRuns.RunAsync(db, syncer, request.AgencyId, time, force: false, logger, cancellationToken);
}

internal static class InsightsRuns
{
    /// <summary>
    /// Runs one sync if allowed (manual: throttle; automatic: once a day). Returns whether it ran.
    /// Whatever happens inside the sync, the run is finished and its error recorded, so a crash
    /// can't leave the agency "started" (not due again for a day) with no visible error.
    /// </summary>
    public static async Task<bool> RunAsync(IApplicationDbContext db, InsightsSyncer syncer, Guid agencyId, TimeProvider time, bool force, ILogger logger, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var state = await db.InsightsSyncStates.SingleOrDefaultAsync(s => s.AgencyId == agencyId, cancellationToken);
        if (state is null)
        {
            state = InsightsSyncState.For(agencyId);
            db.InsightsSyncStates.Add(state);
        }
        if (!force && !state.IsDue(now)) return false;
        state.Start(now); // throws a friendly message when refreshed moments ago
        await db.SaveChangesAsync(cancellationToken);

        SyncOutcome outcome;
        try
        {
            outcome = await syncer.SyncAgencyAsync(agencyId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Insights sync for agency {AgencyId} stopped", agencyId);
            db.DiscardChanges(); // half-applied snapshots/ads from the failed run
            state = await db.InsightsSyncStates.SingleAsync(s => s.AgencyId == agencyId, cancellationToken);
            outcome = new SyncOutcome(0, 1, $"The sync stopped early: {ex.Message}");
        }
        state.Finish(outcome.Synced, outcome.Failed, outcome.FirstError, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
