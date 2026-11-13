using MediatR;
using Microsoft.AspNetCore.Mvc;
using TravelApp.Api.Authorization;
using TravelApp.Application.Features.MetaAccounts;

namespace TravelApp.Api.Endpoints;

public sealed record CompleteMetaLoginRequest(string Code, string State);

public sealed record FinishMetaConnectRequest(IReadOnlyList<string> PageIds, string? AdAccountId);

public static class MetaAccountEndpoints
{
    public static IEndpointRouteBuilder MapMetaAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/meta-accounts").WithTags("Meta accounts").RequireAuthorization();

        group.MapGet("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListMetaAccountsQuery(), ct)));

        // Manual connection with a pasted token ("Advanced").
        group.MapPost("/", async (ConnectMetaAccountCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        group.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DisconnectMetaAccountCommand(id), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.Edit);

        // ── Facebook Login ──
        group.MapGet("/login/status", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetMetaLoginStatusQuery(), ct)));

        group.MapPost("/login/start", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(new { url = await sender.Send(new StartMetaLoginQuery(), ct) }))
            .RequireAuthorization(TeamPolicies.Edit);

        group.MapPost("/login/complete", async (CompleteMetaLoginRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(new { sessionId = await sender.Send(new CompleteMetaLoginCommand(body.Code, body.State), ct) }))
            .RequireAuthorization(TeamPolicies.Edit);

        group.MapGet("/login/sessions/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetMetaConnectSessionQuery(id), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        group.MapPost("/login/sessions/{id:guid}/connect", async (Guid id, FinishMetaConnectRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new FinishMetaConnectCommand(id, body.PageIds, body.AdAccountId), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        // ── Called by Facebook (form-encoded signed_request, verified with the app secret) ──
        var facebook = app.MapGroup("/meta").WithTags("Meta callbacks").AllowAnonymous();

        facebook.MapPost("/deauthorize", async ([FromForm(Name = "signed_request")] string signedRequest, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new MetaDeauthorizedCommand(signedRequest, DeleteData: false), ct);
            return result.Valid ? Results.Ok() : Results.BadRequest();
        }).DisableAntiforgery();

        // Meta expects { url, confirmation_code }; the url shows the request's status to the person.
        facebook.MapPost("/data-deletion", async ([FromForm(Name = "signed_request")] string signedRequest, ISender sender,
            Microsoft.Extensions.Options.IOptions<Application.Common.Interfaces.AppLinksOptions> links, CancellationToken ct) =>
        {
            var result = await sender.Send(new MetaDeauthorizedCommand(signedRequest, DeleteData: true), ct);
            return result.Valid
                ? Results.Json(new { url = links.Value.Frontend($"/meta/deletion?code={result.ConfirmationCode}"), confirmation_code = result.ConfirmationCode })
                : Results.BadRequest();
        }).DisableAntiforgery();

        return app;
    }
}
