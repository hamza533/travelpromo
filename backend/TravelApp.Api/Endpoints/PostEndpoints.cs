using MediatR;
using TravelApp.Api.Authorization;
using TravelApp.Application.Features.Folders;
using TravelApp.Application.Features.Posts;
using TravelApp.Application.Features.Publications;
using TravelApp.Domain.Posts;

namespace TravelApp.Api.Endpoints;

public sealed record UpdatePostRequest(string Caption, IReadOnlyList<string>? Hashtags);

public sealed record PublishPostRequest(
    Guid MetaAccountId,
    bool PublishToFacebook,
    bool PublishToInstagram,
    string? CaptionOverride,
    bool CreateAd = false,
    decimal? DailyBudget = null,
    // Wall-clock time in the agency's time zone ("2026-11-06T09:30"); omit to publish now.
    DateTime? ScheduledForLocal = null);

public sealed record ReschedulePublicationRequest(DateTime ScheduledForLocal);

public static class PostEndpoints
{
    public static IEndpointRouteBuilder MapPostEndpoints(this IEndpointRouteBuilder app)
    {
        var posts = app.MapGroup("/posts").WithTags("Posts").RequireAuthorization();

        posts.MapGet("/", async (PostStatus? status, PostFormat? format, Guid? campaignId, string? folder, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListPostsQuery(status, format, campaignId, FolderFilter.Parse(folder)), ct)));

        posts.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetPostQuery(id), ct)));

        posts.MapPut("/{id:guid}", async (Guid id, UpdatePostRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new UpdatePostCommand(id, body.Caption, body.Hashtags), ct)));

        posts.MapPost("/save", async (SavePostsCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(new { saved = await sender.Send(command, ct) }));

        posts.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DeletePostCommand(id), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.Edit);

        posts.MapPost("/{id:guid}/publications", async (Guid id, PublishPostRequest body, ISender sender, CancellationToken ct) =>
        {
            var publication = await sender.Send(new PublishPostCommand(
                id, body.MetaAccountId, body.PublishToFacebook, body.PublishToInstagram, body.CaptionOverride,
                body.CreateAd, body.DailyBudget, body.ScheduledForLocal), ct);
            // 202: Meta's result arrives asynchronously via the publish workflow.
            return TypedResults.Accepted($"/api/posts/{id}", publication);
        }).RequireAuthorization(TeamPolicies.Publish);

        var publications = app.MapGroup("/publications").WithTags("Publications").RequireAuthorization();

        publications.MapGet("/", async (PublicationStatus? status, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ListPublicationsQuery(status), ct)));

        publications.MapPatch("/{id:guid}", async (Guid id, ReschedulePublicationRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new ReschedulePublicationCommand(id, body.ScheduledForLocal), ct)))
            .RequireAuthorization(TeamPolicies.Publish);

        publications.MapPost("/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new CancelPublicationCommand(id), ct)))
            .RequireAuthorization(TeamPolicies.Publish);

        publications.MapPost("/{id:guid}/retry", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Accepted($"/api/publications/{id}", await sender.Send(new RetryPublicationCommand(id), ct)))
            .RequireAuthorization(TeamPolicies.Publish);

        return app;
    }
}
