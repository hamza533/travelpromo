using MediatR;
using TravelApp.Api.Webhooks;
using System.Text.Json;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Features.AiModels;
using TravelApp.Application.Features.Webhooks;
using TravelApp.Domain.Agencies;

namespace TravelApp.Api.Endpoints;

public sealed record AiGatewayRequest(Guid AgencyId, AiTask Task, JsonElement Request);

/// <summary>Server-to-server callbacks from n8n — authenticated by HMAC signature, not JWT.</summary>
public static class WebhookEndpoints
{
    public static IEndpointRouteBuilder MapWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/webhooks/n8n").WithTags("Webhooks").AllowAnonymous().RequireWebhookSignature();

        group.MapPost("/content-ready", async (ContentReadyWebhookCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)));

        // One rendered post while the round is still running (the studio shows it right away).
        group.MapPost("/post-ready", async (PostReadyWebhookCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)));

        // What the AI noticed in a sample post (style notes, pace, text amount, mood).
        group.MapPost("/sample-analyzed", async (TravelApp.Application.Features.Samples.SampleAnalyzedWebhookCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)));

        group.MapPost("/media-processed", async (MediaProcessedWebhookCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)));

        group.MapPost("/publish-result", async (PublishResultWebhookCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)));

        // The agency's own AI model: same request/response shape as the built-in model, so the
        // workflow's parsing steps are shared. Errors use the {error:{message}} shape the workflow
        // already reads, with a message written for the agency.
        group.MapPost("/ai/generate", async (AiGatewayRequest body, ISender sender, CancellationToken ct) =>
        {
            try
            {
                return Results.Json(await sender.Send(new AiGatewayCommand(body.AgencyId, body.Task, body.Request), ct));
            }
            catch (Exception ex) when (ex is UpstreamServiceException or ConflictException)
            {
                return Results.Json(new { error = new { message = ex.Message } }, statusCode: ex is ConflictException ? 409 : 502);
            }
        });

        return app;
    }
}
