using MediatR;
using TravelApp.Api.Authorization;
using TravelApp.Application.Features.WhatsApp;

namespace TravelApp.Api.Endpoints;

/// <summary>WhatsApp features: the Settings tab (Owner changes it, everyone can read it) and chat links.</summary>
public static class WhatsAppEndpoints
{
    public static IEndpointRouteBuilder MapWhatsAppEndpoints(this IEndpointRouteBuilder app)
    {
        var settings = app.MapGroup("/settings/whatsapp").WithTags("WhatsApp").RequireAuthorization();

        settings.MapGet("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetWhatsAppSettingsQuery(), ct)));

        settings.MapPut("/", async (UpdateWhatsAppSettingsCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.ManageWhatsApp);

        settings.MapGet("/assistant", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetWhatsAppAssistantQuery(), ct)));

        settings.MapPut("/assistant", async (UpdateWhatsAppAssistantCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.ManageWhatsApp);

        settings.MapGet("/follow-ups", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetFollowUpsQuery(), ct)));

        settings.MapPut("/follow-ups", async (UpdateFollowUpsCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.ManageWhatsApp);

        app.MapGet("/posts/{id:guid}/whatsapp-link", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetPostWhatsAppLinkQuery(id), ct)))
            .WithTags("WhatsApp").RequireAuthorization();

        app.MapGet("/tours/{id:guid}/whatsapp-link", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetTourWhatsAppLinkQuery(id), ct)))
            .WithTags("WhatsApp").RequireAuthorization();

        return app;
    }
}
