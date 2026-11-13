using MediatR;
using TravelApp.Api.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelApp.Application.Features.AiModels;
using TravelApp.Application.Features.Settings;

namespace TravelApp.Api.Endpoints;

public static class SettingsEndpoints
{
    public static IEndpointRouteBuilder MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/settings").WithTags("Settings").RequireAuthorization();

        group.MapGet("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetSettingsQuery(), ct)));

        group.MapPut("/profile", async (UpdateAgencyProfileCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        group.MapPut("/preferences", async (UpdatePreferencesCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        // Bearer-token API (no cookies), so the antiforgery check form binding enables by default doesn't apply.
        group.MapPost("/logo", async (IFormFile file, ISender sender, CancellationToken ct) =>
            {
                await using var content = file.OpenReadStream();
                return TypedResults.Ok(await sender.Send(new UploadLogoCommand(content, file.Length), ct));
            })
            .DisableAntiforgery()
            // A bit above the 2 MB logo limit so oversized files get a friendly validation error, not a 413.
            .WithMetadata(new RequestSizeLimitAttribute(4 * 1024 * 1024))
            .RequireAuthorization(TeamPolicies.Edit);

        group.MapDelete("/logo", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new RemoveLogoCommand(), ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        group.MapGet("/ai-video", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetAiVideoUsageQuery(), ct)));

        // Own AI model (bring your own key): anyone can see what's used; only the owner changes it.
        group.MapGet("/ai-model", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetAiModelSettingsQuery(), ct)));

        group.MapPut("/ai-model", async (SaveAiModelSettingsCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.ManageAi);

        group.MapDelete("/ai-model", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new RemoveAiModelSettingsCommand(), ct)))
            .RequireAuthorization(TeamPolicies.ManageAi);

        group.MapPost("/ai-model/test", async (TestAiModelCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.ManageAi);

        group.MapPost("/ai-model/models", async (ListAiModelsCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.ManageAi);

        group.MapGet("/storage", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetStorageUsageQuery(), ct)));

        return app;
    }
}
