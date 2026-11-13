using MediatR;
using TravelApp.Api.Authorization;
using TravelApp.Application.Features.Folders;
using TravelApp.Domain.Folders;

namespace TravelApp.Api.Endpoints;

public sealed record CreateFolderRequest(FolderSection Section, string Name);
public sealed record RenameFolderRequest(string Name);
public sealed record MoveToFolderRequest(FolderSection Section, IReadOnlyList<Guid> ItemIds, Guid? FolderId);

/// <summary>One-level folders for Tours, Media and the Library. Everyone sees them; owners and editors change them.</summary>
public static class FolderEndpoints
{
    public static IEndpointRouteBuilder MapFolderEndpoints(this IEndpointRouteBuilder app)
    {
        var folders = app.MapGroup("/folders").WithTags("Folders").RequireAuthorization();

        folders.MapGet("/", async (FolderSection section, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListFoldersQuery(section), ct)));

        folders.MapPost("/", async (CreateFolderRequest body, ISender sender, CancellationToken ct) =>
        {
            var folder = await sender.Send(new CreateFolderCommand(body.Section, body.Name), ct);
            return TypedResults.Created($"/api/folders/{folder.Id}", folder);
        }).RequireAuthorization(TeamPolicies.Edit);

        folders.MapPut("/{id:guid}", async (Guid id, RenameFolderRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new RenameFolderCommand(id, body.Name), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        folders.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DeleteFolderCommand(id), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.Edit);

        // Into a folder, or out of any folder with folderId null.
        folders.MapPost("/move", async (MoveToFolderRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(new { moved = await sender.Send(new MoveToFolderCommand(body.Section, body.ItemIds, body.FolderId), ct) }))
            .RequireAuthorization(TeamPolicies.Edit);

        return app;
    }
}
