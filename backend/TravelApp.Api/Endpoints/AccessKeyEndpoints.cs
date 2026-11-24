using MediatR;
using TravelApp.Application.Features.AccessKeys;

namespace TravelApp.Api.Endpoints;

/// <summary>Settings → Connected tools. Managed in the app only: access keys can't create or revoke keys.</summary>
public static class AccessKeyEndpoints
{
    public static IEndpointRouteBuilder MapAccessKeyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/access-keys").WithTags("Connected tools").RequireAuthorization();

        group.MapGet("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListAccessKeysQuery(), ct)));
        group.MapPost("/", async (CreateAccessKeyCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)));
        group.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new RevokeAccessKeyCommand(id), ct);
            return TypedResults.NoContent();
        });
        // Open to access keys (Read): lets a connected tool see what its key may do.
        group.MapGet("/current", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetCurrentAccessQuery(), ct)));
        group.MapGet("/activity", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListAccessKeyActivityQuery(), ct)));

        return app;
    }
}
