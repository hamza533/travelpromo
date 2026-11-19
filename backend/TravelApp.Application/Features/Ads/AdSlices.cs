using TravelApp.Application.Common;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Insights;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Ads;

public sealed record AdChangeDto(AdChangeAction Action, string Detail, string By, DateTimeOffset At);

public sealed record AdDto(
    Guid Id,
    Guid PostId,
    string PostHeadline,
    PostFormat Format,
    string? ThumbnailUrl,
    string PageName,
    string MetaAdId,
    string Status,
    bool IsActive,
    bool IsManageable,
    decimal DailyBudget,
    string? Currency,
    DateTimeOffset? EndTime,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastSyncedAt,
    string? LastError,
    long? Reach,
    long? Views,
    long? Clicks,
    decimal? Spend,
    IReadOnlyList<AdChangeDto> History,
    // "Reach" or "WhatsAppChats".
    AdGoal Goal = AdGoal.Reach);

internal sealed class AdReader(IApplicationDbContext db, IMediaStorage storage)
{
    public async Task<List<AdDto>> ToDtosAsync(IReadOnlyCollection<PaidAd> ads, CancellationToken cancellationToken)
    {
        var postIds = ads.Select(a => a.PostId).ToList();
        var adIds = ads.Select(a => a.Id).ToList();
        var publicationIds = ads.Select(a => a.PublicationId).ToList();
        var accountIds = ads.Select(a => a.MetaAccountId).Distinct().ToList();

        var posts = await db.Posts.AsNoTracking().Where(p => postIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        var pages = await db.MetaAccounts.AsNoTracking().Where(m => accountIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.PageName, cancellationToken);
        var history = (await db.AdChanges.AsNoTracking().Where(c => adIds.Contains(c.PaidAdId))
                .Join(db.AgencyUsers, c => c.UserId, u => u.Id, (c, u) => new { Change = c, u.FullName })
                .OrderByDescending(x => x.Change.At).ToListAsync(cancellationToken))
            .ToLookup(x => x.Change.PaidAdId, x => new AdChangeDto(x.Change.Action, x.Change.Detail, x.FullName, x.Change.At));
        var metrics = (await db.InsightSnapshots.AsNoTracking()
                .Where(s => publicationIds.Contains(s.PublicationId) && s.Channel == InsightChannel.Ad)
                .ToListAsync(cancellationToken))
            .GroupBy(s => s.PublicationId).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Date).Last());
        var goals = await db.Publications.AsNoTracking().Where(p => publicationIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.AdGoal, cancellationToken);

        var thumbIds = posts.Values.Select(Thumb).Where(a => a?.MediaFileId is not null).Select(a => a!.MediaFileId!.Value).ToList();
        var files = await db.MediaFiles.AsNoTracking().Where(f => thumbIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.RelativePath, cancellationToken);

        return [.. ads.Select(ad =>
        {
            var post = posts.GetValueOrDefault(ad.PostId);
            var thumb = post is null ? null : Thumb(post);
            var url = thumb?.MediaFileId is { } id && files.TryGetValue(id, out var path) ? storage.GetAppUrl(path) : thumb?.ExternalUrl;
            var m = metrics.GetValueOrDefault(ad.PublicationId);
            return new AdDto(ad.Id, ad.PostId, post?.Headline ?? "Deleted post", post?.Format ?? PostFormat.Reel, url, pages.GetValueOrDefault(ad.MetaAccountId, "Page"),
                ad.MetaAdId, ad.Status, ad.IsActive, ad.IsManageable, ad.DailyBudget, ad.Currency, ad.EndTime, ad.CreatedAt, ad.LastSyncedAt, FriendlyErrors.For(ad.LastError, ErrorArea.Ads),
                m?.Reach, m?.Views, m?.Clicks, m?.Spend, [.. history[ad.Id]], goals.GetValueOrDefault(ad.PublicationId, AdGoal.Reach));
        })];
    }

    public async Task<AdDto> ToDtoAsync(PaidAd ad, CancellationToken cancellationToken) => (await ToDtosAsync([ad], cancellationToken))[0];

    private static PostAsset? Thumb(Post post) =>
        post.Assets.OrderBy(a => a.Role == PostAssetRole.Thumbnail ? 0 : 1).ThenBy(a => a.Order).FirstOrDefault(a => a.Role != PostAssetRole.Video);
}

/// <summary>Loads an agency's ad plus a usable token for its Page connection.</summary>
internal sealed class AdAccess(IApplicationDbContext db, ICurrentUser currentUser, ITokenProtector tokenProtector)
{
    public async Task<(PaidAd Ad, string Token)> LoadAsync(Guid adId, CancellationToken cancellationToken)
    {
        var ad = await db.PaidAds.SingleOrDefaultAsync(a => a.Id == adId && a.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(PaidAd), adId);
        var account = await db.MetaAccounts.SingleAsync(m => m.Id == ad.MetaAccountId, cancellationToken);
        if (account.RevokedAt is not null || account.ProtectedAccessToken.Length == 0)
            throw new ConflictException($"{account.PageName} is disconnected. Reconnect it under Meta accounts to manage this ad.");
        return (ad, tokenProtector.Unprotect(account.ProtectedAccessToken));
    }
}

internal static class AdMessages
{
    public static string NotManageable(PaidAd ad) => ad.Currency is null && ad.MetaAdSetId is not null
        ? "The ad account's currency isn't known yet, so a budget can't be set safely. Refresh the ad from Meta first."
        : "This ad can't be changed yet. Refresh it from Meta first.";
}

// ── Queries ───────────────────────────────────────────────────────────────────

public sealed record ListAdsQuery : IRequest<IReadOnlyList<AdDto>>;

internal sealed class ListAdsHandler(IApplicationDbContext db, ICurrentUser currentUser, AdReader reader) : IRequestHandler<ListAdsQuery, IReadOnlyList<AdDto>>
{
    public async Task<IReadOnlyList<AdDto>> Handle(ListAdsQuery request, CancellationToken cancellationToken)
    {
        // Read-only: rows are added by the publish-result webhook, and backfilled by the insights sync.
        var agencyId = currentUser.AgencyId;
        var ads = await db.PaidAds.AsNoTracking().Where(a => a.AgencyId == agencyId).OrderByDescending(a => a.CreatedAt).Take(200).ToListAsync(cancellationToken);
        return await reader.ToDtosAsync(ads, cancellationToken);
    }
}

// ── Commands (each change is applied in Meta first, then recorded) ────────────

public sealed record RefreshAdCommand(Guid AdId) : IRequest<AdDto>;

internal sealed class RefreshAdHandler(IApplicationDbContext db, AdAccess access, IMetaGraphClient graph, AdReader reader, TimeProvider time) : IRequestHandler<RefreshAdCommand, AdDto>
{
    public async Task<AdDto> Handle(RefreshAdCommand request, CancellationToken cancellationToken)
    {
        var (ad, token) = await access.LoadAsync(request.AdId, cancellationToken);
        var now = time.GetUtcNow();
        try
        {
            var state = await graph.GetAdAsync(ad.MetaAdId, token, cancellationToken);
            ad.ApplySync(state.AdSetId, state.CampaignId, state.Status, state.DailyBudget, state.Currency, state.EndTime, now);
        }
        catch (UpstreamServiceException ex)
        {
            ad.SyncFailed(ex.Message, now);
            await db.SaveChangesAsync(cancellationToken);
            throw;
        }
        await db.SaveChangesAsync(cancellationToken);
        return await reader.ToDtoAsync(ad, cancellationToken);
    }
}

/// <summary>Activate (spends money: campaign, ad set and ad all go ACTIVE) or pause (the ad).</summary>
public sealed record SetAdStatusCommand(Guid AdId, bool Activate) : IRequest<AdDto>;

internal sealed class SetAdStatusHandler(
    IApplicationDbContext db,
    AdAccess access,
    IMetaGraphClient graph,
    ICurrentUser currentUser,
    AdReader reader,
    TimeProvider time,
    ILogger<SetAdStatusHandler> logger)
    : IRequestHandler<SetAdStatusCommand, AdDto>
{
    public async Task<AdDto> Handle(SetAdStatusCommand request, CancellationToken cancellationToken)
    {
        var (ad, token) = await access.LoadAsync(request.AdId, cancellationToken);
        if (!ad.IsManageable) throw new ConflictException(AdMessages.NotManageable(ad));

        if (request.Activate)
        {
            // Everything was created paused; the ad only delivers when all three levels are active.
            // If a later level fails, the earlier ones are paused again so nothing is left live in
            // Meta without a record here.
            var activated = new List<string>();
            try
            {
                foreach (var id in new[] { ad.MetaCampaignId!, ad.MetaAdSetId!, ad.MetaAdId })
                {
                    await graph.SetStatusAsync(id, PaidAd.Active, token, cancellationToken);
                    activated.Add(id);
                }
            }
            catch (UpstreamServiceException ex) when (activated.Count > 0)
            {
                var stuck = new List<string>();
                foreach (var id in Enumerable.Reverse(activated))
                {
                    try { await graph.SetStatusAsync(id, PaidAd.Paused, token, CancellationToken.None); }
                    catch (UpstreamServiceException rollback)
                    {
                        stuck.Add(id);
                        logger.LogWarning(rollback, "Could not pause {ObjectId} after a failed activation of ad {AdId}", id, ad.MetaAdId);
                    }
                }
                if (stuck.Count > 0)
                    logger.LogWarning("Ad {AdId}: activation rollback left {Objects} active", ad.MetaAdId, string.Join(", ", stuck));
                throw new UpstreamServiceException(stuck.Count == 0
                    ? "Facebook didn't switch this ad on, so it stays paused and nothing is spent. Please try again."
                    : "Facebook didn't switch this ad on, and part of it may still be on in Facebook Ads Manager. Pause it there to be safe.", ex);
            }
        }
        else
        {
            await graph.SetStatusAsync(ad.MetaAdId, PaidAd.Paused, token, cancellationToken);
        }

        db.AdChanges.Add(ad.ChangeStatus(request.Activate, currentUser.UserId, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        return await reader.ToDtoAsync(ad, cancellationToken);
    }
}

public sealed record UpdateAdCommand(Guid AdId, decimal? DailyBudget, DateOnly? EndDate, bool ClearEndDate) : IRequest<AdDto>;

internal sealed class UpdateAdValidator : AbstractValidator<UpdateAdCommand>
{
    public UpdateAdValidator()
    {
        RuleFor(x => x.DailyBudget).GreaterThan(0).LessThanOrEqualTo(1_000_000).When(x => x.DailyBudget is not null);
        RuleFor(x => x).Must(x => x.DailyBudget is not null || x.EndDate is not null || x.ClearEndDate).WithName("dailyBudget").WithMessage("Change the budget or the end date.");
    }
}

internal sealed class UpdateAdHandler(IApplicationDbContext db, AdAccess access, IMetaGraphClient graph, ICurrentUser currentUser, AdReader reader, TimeProvider time)
    : IRequestHandler<UpdateAdCommand, AdDto>
{
    public async Task<AdDto> Handle(UpdateAdCommand request, CancellationToken cancellationToken)
    {
        var (ad, token) = await access.LoadAsync(request.AdId, cancellationToken);
        if (!ad.IsManageable) throw new ConflictException(AdMessages.NotManageable(ad));
        var now = time.GetUtcNow();

        // End of the chosen day, UTC; validated by the domain before anything is sent to Meta.
        DateTimeOffset? end = request.EndDate is { } d ? new DateTimeOffset(d.ToDateTime(new TimeOnly(23, 59)), TimeSpan.Zero) : null;
        if (end is { } e && e <= now) throw new ConflictException("The end date must be in the future.");
        if (request.DailyBudget is <= 0) throw new ConflictException("The daily budget must be above 0.");

        await graph.UpdateAdSetAsync(ad.MetaAdSetId!, request.DailyBudget, ad.Currency, end, request.ClearEndDate, token, cancellationToken);

        if (request.DailyBudget is { } budget && budget != ad.DailyBudget) db.AdChanges.Add(ad.ChangeBudget(budget, currentUser.UserId, now));
        if (end is not null || request.ClearEndDate) db.AdChanges.Add(ad.ChangeEndTime(end, currentUser.UserId, now));
        await db.SaveChangesAsync(cancellationToken);
        return await reader.ToDtoAsync(ad, cancellationToken);
    }
}
