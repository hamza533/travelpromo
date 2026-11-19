using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using TravelApp.Api.Authorization;
using TravelApp.Api.Webhooks;
using TravelApp.Application.Features.WhatsApp;
using TravelApp.Infrastructure.Security;

namespace TravelApp.Api.Endpoints;

/// <summary>WhatsApp Business: Meta's callback address, the number connection and the team inbox.</summary>
public static class WhatsAppInboxEndpoints
{
    public sealed record SuggestionBody(string? Text);
    public sealed record AiBody(bool Paused);

    public static IEndpointRouteBuilder MapWhatsAppInboxEndpoints(this IEndpointRouteBuilder app)
    {
        // ── Meta's callbacks (no login; the POST is checked against Meta's signature) ──
        var hook = app.MapGroup("/webhooks/meta/whatsapp").WithTags("Webhooks").AllowAnonymous();

        // Registering the address in Meta's dashboard: echo the challenge when the shared word matches.
        hook.MapGet("/", (
            [FromQuery(Name = "hub.mode")] string? mode,
            [FromQuery(Name = "hub.verify_token")] string? token,
            [FromQuery(Name = "hub.challenge")] string? challenge,
            MetaWebhookSignature signature) =>
            mode == "subscribe" && challenge is not null && signature.VerifyToken(token)
                ? Results.Text(challenge, "text/plain")
                : Results.StatusCode(StatusCodes.Status403Forbidden));

        // Messages, delivery updates and phone-app replies. Answer fast; Meta retries anything but 200.
        hook.MapPost("/", async (JsonElement payload, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new IngestWhatsAppWebhookCommand(payload), ct);
            return Results.Ok();
        }).RequireMetaSignature();

        // ── Connection (Owner changes it) ──
        var connection = app.MapGroup("/whatsapp/connection").WithTags("WhatsApp").RequireAuthorization();
        connection.MapGet("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetWhatsAppConnectionQuery(), ct)));
        connection.MapPost("/signup", async (CompleteWhatsAppSignupCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.ManageWhatsApp);
        connection.MapPost("/test-number", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ConnectWhatsAppTestNumberCommand(), ct)))
            .RequireAuthorization(TeamPolicies.ManageWhatsApp);
        connection.MapPost("/sync-phone-app", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new SyncWhatsAppPhoneAppCommand(), ct)))
            .RequireAuthorization(TeamPolicies.ManageWhatsApp);
        connection.MapDelete("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new DisconnectWhatsAppCommand(), ct)))
            .RequireAuthorization(TeamPolicies.ManageWhatsApp);

        // ── Inbox (everyone reads; Editors and the Owner reply) ──
        var inbox = app.MapGroup("/whatsapp").WithTags("WhatsApp").RequireAuthorization();
        inbox.MapGet("/media/{messageId:guid}", async (Guid messageId, ISender sender, CancellationToken ct) =>
        {
            var file = await sender.Send(new GetWhatsAppMediaQuery(messageId), ct);
            // Private: never cached by shared caches; Range requests let the audio player seek.
            return Results.Stream(file.Content, file.ContentType, enableRangeProcessing: true);
        });
        inbox.MapGet("/summary", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetInboxSummaryQuery(), ct)));
        inbox.MapGet("/conversations", async (InboxFilter? filter, string? search, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListConversationsQuery(filter ?? InboxFilter.All, search), ct)));
        inbox.MapGet("/conversations/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetConversationQuery(id), ct)));
        inbox.MapPost("/conversations/{id:guid}/read", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new MarkConversationReadCommand(id), ct);
            return TypedResults.NoContent();
        });
        inbox.MapPost("/conversations/{id:guid}/messages", async (Guid id, SuggestionBody body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new SendWhatsAppReplyCommand(id, body.Text ?? string.Empty), ct)))
            .RequireAuthorization(TeamPolicies.Edit);
        inbox.MapPost("/conversations/{id:guid}/suggestions/{messageId:guid}/send", async (Guid id, Guid messageId, SuggestionBody body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new SendSuggestionCommand(id, messageId, body.Text), ct)))
            .RequireAuthorization(TeamPolicies.Edit);
        inbox.MapDelete("/conversations/{id:guid}/suggestions/{messageId:guid}", async (Guid id, Guid messageId, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new DiscardSuggestionCommand(id, messageId), ct)))
            .RequireAuthorization(TeamPolicies.Edit);
        inbox.MapPost("/conversations/{id:guid}/ai", async (Guid id, AiBody body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new SetConversationAiCommand(id, body.Paused), ct)))
            .RequireAuthorization(TeamPolicies.Edit);
        inbox.MapPatch("/conversations/{id:guid}", async (Guid id, UpdateConversationCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command with { ConversationId = id }, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        inbox.MapPost("/conversations/{id:guid}/follow-ups", async (Guid id, SendFollowUpCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command with { ConversationId = id }, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        return app;
    }
}
