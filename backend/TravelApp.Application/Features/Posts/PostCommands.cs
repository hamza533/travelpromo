using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Posts;

// ── Edit caption / hashtags ───────────────────────────────────────────────────

public sealed record UpdatePostCommand(Guid PostId, string Caption, IReadOnlyList<string>? Hashtags) : IRequest<PostDto>;

internal sealed class UpdatePostValidator : AbstractValidator<UpdatePostCommand>
{
    public UpdatePostValidator()
    {
        RuleFor(x => x.Caption).MaximumLength(2200); // Instagram caption limit
        RuleFor(x => x.Hashtags).Must(h => h is null || h.Count <= 30).WithMessage("At most 30 hashtags.");
        RuleForEach(x => x.Hashtags).MaximumLength(60);
    }
}

internal sealed class UpdatePostHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time, ISender sender)
    : IRequestHandler<UpdatePostCommand, PostDto>
{
    public async Task<PostDto> Handle(UpdatePostCommand request, CancellationToken cancellationToken)
    {
        var post = await db.Posts.SingleOrDefaultAsync(p => p.Id == request.PostId && p.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Post), request.PostId);
        post.EditCopy(request.Caption, request.Hashtags ?? [], time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await sender.Send(new GetPostQuery(post.Id), cancellationToken);
    }
}

// ── Save drafts to the library ────────────────────────────────────────────────

public sealed record SavePostsCommand(IReadOnlyList<Guid> PostIds) : IRequest<int>;

internal sealed class SavePostsValidator : AbstractValidator<SavePostsCommand>
{
    public SavePostsValidator() => RuleFor(x => x.PostIds).NotEmpty().Must(ids => ids.Count <= 50);
}

internal sealed class SavePostsHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<SavePostsCommand, int>
{
    public async Task<int> Handle(SavePostsCommand request, CancellationToken cancellationToken)
    {
        var posts = await db.Posts
            .Where(p => request.PostIds.Contains(p.Id) && p.AgencyId == currentUser.AgencyId)
            .ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        foreach (var post in posts) post.Save(now);
        await db.SaveChangesAsync(cancellationToken);
        return posts.Count;
    }
}

// ── Delete (frees storage) ────────────────────────────────────────────────────

public sealed record DeletePostCommand(Guid PostId) : IRequest;

internal sealed class DeletePostHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage)
    : IRequestHandler<DeletePostCommand>
{
    public async Task Handle(DeletePostCommand request, CancellationToken cancellationToken)
    {
        var post = await db.Posts.SingleOrDefaultAsync(p => p.Id == request.PostId && p.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Post), request.PostId);

        if (await db.Publications.AnyAsync(p => p.PostId == post.Id && p.Status == PublicationStatus.Publishing, cancellationToken))
            throw new ConflictException("This post is being published right now. Try again once that finishes.");

        // Scheduled publications go with the post (cascade); published ones stay live on Meta.
        var fileIds = post.OwnedMediaFileIds.ToList();
        var files = await db.MediaFiles.Where(f => fileIds.Contains(f.Id)).ToListAsync(cancellationToken);
        db.MediaFiles.RemoveRange(files);
        db.Posts.Remove(post);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var file in files) await storage.DeleteAsync(file.RelativePath, CancellationToken.None);
    }
}
