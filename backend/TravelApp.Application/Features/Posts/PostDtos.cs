using TravelApp.Application.Common;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Posts;

public sealed record PostAssetDto(PostAssetRole Role, int Order, string Url);

public sealed record PublicationDto(
    Guid Id,
    Guid PostId,
    Guid MetaAccountId,
    string PageName,
    IReadOnlyList<string> Platforms,
    bool CreateAd,
    decimal? DailyBudget,
    string Caption,
    DateTimeOffset ScheduledForUtc,
    PublicationStatus Status,
    string? LastError,
    string? FacebookPostId,
    string? InstagramMediaId,
    string? MetaAdId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record PostDto(
    Guid Id,
    Guid CampaignId,
    string CampaignTitle,
    int GenerationRound,
    PostFormat Format,
    VideoConcept Concept,
    string Headline,
    string Caption,
    IReadOnlyList<string> Hashtags,
    IReadOnlyList<string> SearchKeywords,
    decimal AiScore,
    string? AiRationale,
    int? DurationSeconds,
    PostStatus Status,
    long SizeBytes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SavedAt,
    // Highest AI score among the posts of the same format in its generation round.
    bool IsRecommended,
    IReadOnlyList<PostAssetDto> Assets,
    IReadOnlyList<PublicationDto> Publications,
    Guid? FolderId = null,
    // Written by a connected tool (e.g. "Claude") rather than the app's AI; null for AI drafts.
    string? FromTool = null);

/// <summary>
/// Loads everything a set of posts needs for display — file URLs and sizes, campaign titles,
/// publications, the "AI pick" flag — in a fixed number of queries regardless of list length.
/// </summary>
internal sealed class PostReader(IApplicationDbContext db, IMediaStorage storage)
{
    public async Task<IReadOnlyList<PostDto>> ToDtosAsync(IReadOnlyList<Post> posts, CancellationToken cancellationToken)
    {
        if (posts.Count == 0) return [];

        var postIds = posts.Select(p => p.Id).ToList();
        var fileIds = posts.SelectMany(p => p.OwnedMediaFileIds).Distinct().ToList();
        var campaignIds = posts.Select(p => p.CampaignId).Distinct().ToList();

        var files = await db.MediaFiles.AsNoTracking()
            .Where(f => fileIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => new { f.RelativePath, f.SizeBytes }, cancellationToken);

        var titles = await db.Campaigns.AsNoTracking()
            .Where(c => campaignIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Title, cancellationToken);

        var publications = (await db.Publications.AsNoTracking()
                .Where(p => postIds.Contains(p.PostId))
                .Join(db.MetaAccounts, p => p.MetaAccountId, m => m.Id, (p, m) => new { Publication = p, m.PageName })
                .ToListAsync(cancellationToken))
            .ToLookup(x => x.Publication.PostId, x => ToDto(x.Publication, x.PageName));

        // "AI pick": best score per (campaign, round, format), across all of that round's posts.
        var rounds = posts.Select(p => new { p.CampaignId, p.GenerationRound }).Distinct().ToList();
        var roundCampaigns = rounds.Select(r => r.CampaignId).Distinct().ToList();
        var bestScores = (await db.Posts.AsNoTracking()
                .Where(p => roundCampaigns.Contains(p.CampaignId))
                .GroupBy(p => new { p.CampaignId, p.GenerationRound, p.Format })
                .Select(g => new { g.Key.CampaignId, g.Key.GenerationRound, g.Key.Format, Best = g.Max(p => p.AiScore) })
                .ToListAsync(cancellationToken))
            .ToDictionary(x => (x.CampaignId, x.GenerationRound, x.Format), x => x.Best);

        return [.. posts.Select(post =>
        {
            var assets = post.Assets.Select(a => new PostAssetDto(
                a.Role,
                a.Order,
                a.MediaFileId is { } id && files.TryGetValue(id, out var file) ? storage.GetAppUrl(file.RelativePath) : a.ExternalUrl ?? string.Empty)).ToList();
            var size = post.OwnedMediaFileIds.Sum(id => files.TryGetValue(id, out var f) ? f.SizeBytes : 0);
            var best = bestScores.GetValueOrDefault((post.CampaignId, post.GenerationRound, post.Format));

            return new PostDto(
                post.Id, post.CampaignId, titles.GetValueOrDefault(post.CampaignId, string.Empty), post.GenerationRound,
                post.Format, post.Concept, post.Headline, post.Caption, post.Hashtags, post.SearchKeywords,
                post.AiScore, post.AiRationale, post.DurationSeconds, post.Status, size, post.CreatedAt, post.SavedAt,
                IsRecommended: post.Origin == PostOrigin.Generated && post.AiScore == best, assets,
                [.. publications[post.Id].OrderByDescending(p => p.ScheduledForUtc)], post.FolderId,
                post.Origin == PostOrigin.ConnectedTool ? post.OriginToolName ?? "Connected tool" : null);
        })];
    }

    public static PublicationDto ToDto(Publication p, string pageName) => new(
        p.Id, p.PostId, p.MetaAccountId, pageName,
        [.. Enum.GetValues<PublishPlatforms>().Where(f => f != PublishPlatforms.None && p.Platforms.HasFlag(f)).Select(f => f.ToString())],
        p.CreateAd, p.DailyBudget, p.Caption, p.ScheduledForUtc, p.Status, FriendlyErrors.For(p.LastError, ErrorArea.Publishing),
        p.FacebookPostId, p.InstagramMediaId, p.MetaAdId, p.CreatedAt, p.CompletedAt);
}
