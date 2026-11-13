using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Folders;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Folders;

public sealed record FolderDto(Guid Id, FolderSection Section, string Name, int ItemCount, DateTimeOffset CreatedAt);

/// <summary>Filter for the Tours/Media/Library lists: a folder, the unfiled items, or everything (null).</summary>
public sealed record FolderFilter(Guid? FolderId, bool Unfiled)
{
    /// <summary>Parses the `folder` query value: a folder id, "unfiled", or empty for all.</summary>
    public static FolderFilter? Parse(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null
        : value.Equals("unfiled", StringComparison.OrdinalIgnoreCase) ? new FolderFilter(null, true)
        : Guid.TryParse(value, out var id) ? new FolderFilter(id, false)
        : null;
}

internal static class FolderCounts
{
    /// <summary>Items per folder (the Library counts saved posts only, like the page shows).</summary>
    public static async Task<Dictionary<Guid, int>> ForSectionAsync(IApplicationDbContext db, Guid agencyId, FolderSection section, CancellationToken cancellationToken)
    {
        var ids = section switch
        {
            FolderSection.Tours => db.Tours.Where(t => t.AgencyId == agencyId && t.FolderId != null).Select(t => t.FolderId!.Value),
            FolderSection.Media => db.MediaAssets.Where(a => a.AgencyId == agencyId && a.FolderId != null).Select(a => a.FolderId!.Value),
            _ => db.Posts.Where(p => p.AgencyId == agencyId && p.Status == PostStatus.Saved && p.FolderId != null).Select(p => p.FolderId!.Value),
        };
        return await ids.GroupBy(id => id).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
    }
}

public sealed record ListFoldersQuery(FolderSection Section) : IRequest<IReadOnlyList<FolderDto>>;

internal sealed class ListFoldersHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<ListFoldersQuery, IReadOnlyList<FolderDto>>
{
    public async Task<IReadOnlyList<FolderDto>> Handle(ListFoldersQuery request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var folders = await db.Folders.AsNoTracking()
            .Where(f => f.AgencyId == agencyId && f.Section == request.Section)
            .OrderBy(f => f.Name).Take(200)
            .ToListAsync(cancellationToken);
        var counts = await FolderCounts.ForSectionAsync(db, agencyId, request.Section, cancellationToken);
        return [.. folders.Select(f => new FolderDto(f.Id, f.Section, f.Name, counts.GetValueOrDefault(f.Id), f.CreatedAt))];
    }
}

internal static class FolderNames
{
    public const int MaxFoldersPerSection = 200;

    /// <summary>Rejects a name another folder of the section already uses (ignoring case).</summary>
    public static async Task EnsureUniqueAsync(IApplicationDbContext db, Guid agencyId, FolderSection section, string name, Guid? except, CancellationToken cancellationToken)
    {
        var lower = name.ToLower();
        if (await db.Folders.AnyAsync(f => f.AgencyId == agencyId && f.Section == section && f.Name.ToLower() == lower && f.Id != except, cancellationToken))
            throw new ValidationException([new ValidationFailure("name", "A folder with this name already exists.")]);
    }
}

public sealed record CreateFolderCommand(FolderSection Section, string Name) : IRequest<FolderDto>;

internal sealed class CreateFolderValidator : AbstractValidator<CreateFolderCommand>
{
    public CreateFolderValidator()
    {
        RuleFor(x => x.Section).IsInEnum();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Give the folder a name.")
            .MaximumLength(Folder.MaxNameLength).WithMessage($"Keep folder names under {Folder.MaxNameLength} characters.");
    }
}

internal sealed class CreateFolderHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<CreateFolderCommand, FolderDto>
{
    public async Task<FolderDto> Handle(CreateFolderCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var name = Folder.CleanName(request.Name);
        if (await db.Folders.CountAsync(f => f.AgencyId == agencyId && f.Section == request.Section, cancellationToken) >= FolderNames.MaxFoldersPerSection)
            throw new ValidationException([new ValidationFailure("name", $"You can have up to {FolderNames.MaxFoldersPerSection} folders here.")]);
        await FolderNames.EnsureUniqueAsync(db, agencyId, request.Section, name, null, cancellationToken);

        var folder = Folder.Create(agencyId, request.Section, name, time.GetUtcNow());
        db.Folders.Add(folder);
        await db.SaveChangesAsync(cancellationToken);
        return new FolderDto(folder.Id, folder.Section, folder.Name, 0, folder.CreatedAt);
    }
}

public sealed record RenameFolderCommand(Guid Id, string Name) : IRequest<FolderDto>;

internal sealed class RenameFolderHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<RenameFolderCommand, FolderDto>
{
    public async Task<FolderDto> Handle(RenameFolderCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var folder = await db.Folders.SingleOrDefaultAsync(f => f.Id == request.Id && f.AgencyId == agencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Folder), request.Id);
        var name = Folder.CleanName(request.Name);
        await FolderNames.EnsureUniqueAsync(db, agencyId, folder.Section, name, folder.Id, cancellationToken);
        folder.Rename(name, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        var counts = await FolderCounts.ForSectionAsync(db, agencyId, folder.Section, cancellationToken);
        return new FolderDto(folder.Id, folder.Section, folder.Name, counts.GetValueOrDefault(folder.Id), folder.CreatedAt);
    }
}

/// <summary>Deletes the folder only; its items become unfiled (the foreign key sets them to null).</summary>
public sealed record DeleteFolderCommand(Guid Id) : IRequest;

internal sealed class DeleteFolderHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<DeleteFolderCommand>
{
    public async Task Handle(DeleteFolderCommand request, CancellationToken cancellationToken)
    {
        var folder = await db.Folders.SingleOrDefaultAsync(f => f.Id == request.Id && f.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Folder), request.Id);
        db.Folders.Remove(folder);
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Moves items of one section into a folder of that section, or out of any folder (null).</summary>
public sealed record MoveToFolderCommand(FolderSection Section, IReadOnlyList<Guid> ItemIds, Guid? FolderId) : IRequest<int>;

internal sealed class MoveToFolderValidator : AbstractValidator<MoveToFolderCommand>
{
    public MoveToFolderValidator()
    {
        RuleFor(x => x.Section).IsInEnum();
        RuleFor(x => x.ItemIds).NotEmpty().WithMessage("Choose something to move.")
            .Must(ids => ids.Count <= 200).WithMessage("Move at most 200 items at a time.");
    }
}

internal sealed class MoveToFolderHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<MoveToFolderCommand, int>
{
    public async Task<int> Handle(MoveToFolderCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        if (request.FolderId is { } folderId
            && !await db.Folders.AnyAsync(f => f.Id == folderId && f.AgencyId == agencyId && f.Section == request.Section, cancellationToken))
            throw new NotFoundException(nameof(Folder), folderId);

        var ids = request.ItemIds.Distinct().ToList();
        var moved = 0;
        switch (request.Section)
        {
            case FolderSection.Tours:
                foreach (var tour in await db.Tours.Where(t => t.AgencyId == agencyId && ids.Contains(t.Id)).ToListAsync(cancellationToken)) { tour.MoveToFolder(request.FolderId); moved++; }
                break;
            case FolderSection.Media:
                foreach (var asset in await db.MediaAssets.Where(a => a.AgencyId == agencyId && ids.Contains(a.Id)).ToListAsync(cancellationToken)) { asset.MoveToFolder(request.FolderId); moved++; }
                break;
            default:
                foreach (var post in await db.Posts.Where(p => p.AgencyId == agencyId && ids.Contains(p.Id)).ToListAsync(cancellationToken)) { post.MoveToFolder(request.FolderId); moved++; }
                break;
        }
        if (moved == 0) throw new NotFoundException(request.Section == FolderSection.Tours ? "Tour" : request.Section == FolderSection.Media ? "MediaAsset" : "Post", ids[0]);
        await db.SaveChangesAsync(cancellationToken);
        return moved;
    }
}
