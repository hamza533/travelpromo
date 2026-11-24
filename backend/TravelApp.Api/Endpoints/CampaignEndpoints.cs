using MediatR;
using TravelApp.Api.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using TravelApp.Application.Features.Campaigns;
using TravelApp.Domain.Campaigns;

namespace TravelApp.Api.Endpoints;

public sealed record RevisionRequest(string Notes);

public static class CampaignEndpoints
{
    public static IEndpointRouteBuilder MapCampaignEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/campaigns").WithTags("Campaigns").RequireAuthorization();

        group.MapGet("/", async (CampaignStatus? status, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListCampaignsQuery(status), ct)));

        group.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetCampaignQuery(id), ct)));

        group.MapPost("/", async (CreateCampaignCommand command, ISender sender, CancellationToken ct) =>
            AcceptedStatus(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        // Posts a connected tool wrote, rendered as drafts with the brand kit (no AI copy).
        group.MapPost("/from-copy", async (CreateFromCopyCommand command, ISender sender, CancellationToken ct) =>
            AcceptedStatus(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        // Revisions and retries are review actions: any member may ask for new drafts.

        group.MapPost("/{id:guid}/revisions", async (Guid id, RevisionRequest body, ISender sender, CancellationToken ct) =>
            AcceptedStatus(await sender.Send(new RequestRevisionCommand(id, body.Notes), ct)));

        group.MapPost("/{id:guid}/retry", async (Guid id, ISender sender, CancellationToken ct) =>
            AcceptedStatus(await sender.Send(new RetryGenerationCommand(id), ct)));

        // Approving/publishing moved to posts: POST /api/posts/{postId}/publications.
        return app;
    }

    // 202: the work continues in n8n; poll the Location for progress.
    private static Accepted<CampaignStatusResponse> AcceptedStatus(CampaignStatusResponse response) =>
        TypedResults.Accepted($"/api/campaigns/{response.Id}", response);
}
