using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Insights;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Insights;

public sealed record SyncOutcome(int Synced, int Failed, string? FirstError);

/// <summary>
/// Pulls today's lifetime metrics for an agency's published posts (Facebook, Instagram) and paid
/// ads, and refreshes each ad's status and budget. One failing item never stops the rest.
/// </summary>
internal sealed class InsightsSyncer(
    IApplicationDbContext db,
    IMetaGraphClient graph,
    ITokenProtector tokenProtector,
    TimeProvider time,
    ILogger<InsightsSyncer> logger)
{
    /// <summary>Organic metrics stop moving after a few weeks; older posts aren't re-polled.</summary>
    private static readonly TimeSpan Window = TimeSpan.FromDays(90);

    public async Task<SyncOutcome> SyncAgencyAsync(Guid agencyId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var since = now - Window;

        var publications = await db.Publications
            .Where(p => p.AgencyId == agencyId
                        && (p.Status == PublicationStatus.Published || p.Status == PublicationStatus.PartiallyPublished)
                        && p.CompletedAt >= since)
            .ToListAsync(cancellationToken);
        await EnsureAdsAsync(publications, now, cancellationToken);

        var accountIds = publications.Select(p => p.MetaAccountId).Distinct().ToList();
        var accounts = await db.MetaAccounts.Where(m => accountIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, cancellationToken);
        var publicationIds = publications.Select(p => p.Id).ToList();
        var ads = await db.PaidAds.Where(a => publicationIds.Contains(a.PublicationId)).ToDictionaryAsync(a => a.PublicationId, cancellationToken);
        var snapshots = await db.InsightSnapshots.Where(s => publicationIds.Contains(s.PublicationId) && s.Date == today).ToListAsync(cancellationToken);

        int synced = 0, failed = 0;
        string? firstError = null;
        void Fail(string what, Exception ex)
        {
            failed++;
            firstError ??= $"{what}: {ex.Message}";
            logger.LogInformation("Insights sync for {AgencyId}: {What} failed: {Message}", agencyId, what, ex.Message);
        }

        foreach (var group in publications.GroupBy(p => p.MetaAccountId))
        {
            if (!accounts.TryGetValue(group.Key, out var account) || account.RevokedAt is not null || account.ProtectedAccessToken.Length == 0)
            {
                Fail(account?.PageName ?? "Page", new InvalidOperationException("the Page is disconnected; reconnect it to keep insights updating."));
                continue;
            }

            string userToken;
            try { userToken = tokenProtector.Unprotect(account.ProtectedAccessToken); }
            catch (Exception ex) { Fail(account.PageName, ex); continue; }

            string? pageToken = null;
            foreach (var publication in group)
            {
                if (publication.FacebookPostId is { } fbId)
                {
                    try
                    {
                        pageToken ??= await graph.GetPageTokenAsync(account.FacebookPageId, userToken, cancellationToken);
                        var metrics = await graph.GetFacebookPostMetricsAsync(fbId, pageToken, cancellationToken);
                        Upsert(snapshots, publication, InsightChannel.Facebook, fbId, metrics, today, now);
                        synced++;
                    }
                    catch (UpstreamServiceException ex) { Fail("Facebook post", ex); }
                }

                if (publication.InstagramMediaId is { } igId)
                {
                    try
                    {
                        var metrics = await graph.GetInstagramMediaMetricsAsync(igId, userToken, cancellationToken);
                        Upsert(snapshots, publication, InsightChannel.Instagram, igId, metrics, today, now);
                        synced++;
                    }
                    catch (UpstreamServiceException ex) { Fail("Instagram post", ex); }
                }

                if (ads.TryGetValue(publication.Id, out var ad))
                {
                    try
                    {
                        var state = await graph.GetAdAsync(ad.MetaAdId, userToken, cancellationToken);
                        ad.ApplySync(state.AdSetId, state.CampaignId, state.Status, state.DailyBudget, state.Currency, state.EndTime, now);
                        var metrics = await graph.GetAdMetricsAsync(ad.MetaAdId, userToken, cancellationToken);
                        Upsert(snapshots, publication, InsightChannel.Ad, ad.MetaAdId, metrics, today, now);
                        synced++;
                    }
                    catch (UpstreamServiceException ex)
                    {
                        ad.SyncFailed(ex.Message, now);
                        Fail("Ad", ex);
                    }
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return new SyncOutcome(synced, failed, firstError);
    }

    /// <summary>
    /// Every publication that created an ad gets a PaidAd row: normally the publish-result webhook
    /// adds it; this backfills ads created before the ads manager existed (or a missed webhook).
    /// </summary>
    private async Task EnsureAdsAsync(List<Publication> publications, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var withAds = publications.Where(p => p.MetaAdId is not null).ToList();
        if (withAds.Count == 0) return;
        var adIds = withAds.Select(p => p.MetaAdId!).ToList();
        var known = (await db.PaidAds.Where(a => adIds.Contains(a.MetaAdId)).Select(a => a.MetaAdId).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var p in withAds.Where(p => !known.Contains(p.MetaAdId!)))
            await db.InsertPaidAdIfMissingAsync(PaidAd.FromPublication(p.AgencyId, p.Id, p.PostId, p.MetaAccountId, p.MetaAdId!, p.DailyBudget ?? 0, p.CompletedAt ?? now), cancellationToken);
    }

    private void Upsert(List<InsightSnapshot> today, Publication publication, InsightChannel channel, string externalId, MetaMetrics m, DateOnly date, DateTimeOffset now)
    {
        var snapshot = today.SingleOrDefault(s => s.PublicationId == publication.Id && s.Channel == channel);
        if (snapshot is null)
        {
            snapshot = InsightSnapshot.Create(publication.AgencyId, publication.PostId, publication.Id, channel, externalId, date, now);
            db.InsightSnapshots.Add(snapshot);
            today.Add(snapshot);
        }
        snapshot.Update(m.Reach, m.Views, m.VideoPlays, m.Engagements, m.Clicks, m.Spend, now);
    }
}
