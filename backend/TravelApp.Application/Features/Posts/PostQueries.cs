using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Posts;

/// <summary>The library: saved posts by default; drafts and filters on request.</summary>
public sealed record ListPostsQuery(PostStatus? Status, PostFormat? Format, Guid? CampaignId, Folders.FolderFilter? Folder = null) : IRequest<IReadOnlyList<PostDto>>;

internal sealed class ListPostsHandler(IApplicationDbContext db, ICurrentUser currentUser, PostReader reader)
    : IRequestHandler<ListPostsQuery, IReadOnlyList<PostDto>>
{
    private const int MaxResults = 200;

    public async Task<IReadOnlyList<PostDto>> Handle(ListPostsQuery request, CancellationToken cancellationToken)
    {
        var query = db.Posts.AsNoTracking().Where(p => p.AgencyId == currentUser.AgencyId);
        query = query.Where(p => p.Status == (request.Status ?? PostStatus.Saved));
        if (request.Format is { } format) query = query.Where(p => p.Format == format);
        if (request.CampaignId is { } campaignId) query = query.Where(p => p.CampaignId == campaignId);
        if (request.Folder is { } folder)
            query = folder.Unfiled ? query.Where(p => p.FolderId == null) : query.Where(p => p.FolderId == folder.FolderId);

        var posts = await query
            .OrderByDescending(p => p.SavedAt ?? p.CreatedAt)
            .Take(MaxResults)
            .ToListAsync(cancellationToken);
        return await reader.ToDtosAsync(posts, cancellationToken);
    }
}

public sealed record GetPostQuery(Guid PostId) : IRequest<PostDto>;

internal sealed class GetPostHandler(IApplicationDbContext db, ICurrentUser currentUser, PostReader reader)
    : IRequestHandler<GetPostQuery, PostDto>
{
    public async Task<PostDto> Handle(GetPostQuery request, CancellationToken cancellationToken)
    {
        var post = await db.Posts.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == request.PostId && p.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Post), request.PostId);
        return (await reader.ToDtosAsync([post], cancellationToken))[0];
    }
}
