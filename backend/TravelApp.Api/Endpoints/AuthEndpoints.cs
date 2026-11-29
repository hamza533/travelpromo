using MediatR;
using TravelApp.Application.Features.Auth;

namespace TravelApp.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Auth").AllowAnonymous();

        // FromServer is decided here, never taken from the body: only a call from the server itself (loopback,
        // e.g. scripts/server/create-owner.sh) counts. Requests through Caddy come from another container.
        group.MapPost("/register", async (RegisterCommand command, HttpContext http, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command with { FromServer = http.Connection.RemoteIpAddress is { } ip && System.Net.IPAddress.IsLoopback(ip) }, ct)));

        group.MapPost("/login", async (LoginCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)));

        return app;
    }
}
