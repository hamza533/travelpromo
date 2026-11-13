using MediatR;
using TravelApp.Api.Authorization;
using TravelApp.Application.Features.Ads;
using TravelApp.Application.Features.Insights;

namespace TravelApp.Api.Endpoints;

public sealed record SetAdStatusRequest(bool Activate);

public sealed record UpdateAdRequest(decimal? DailyBudget, DateOnly? EndDate, bool ClearEndDate);

public static class InsightsEndpoints
{
    public static IEndpointRouteBuilder MapInsightsEndpoints(this IEndpointRouteBuilder app)
    {
        // Ads spend money: changing them needs the Publish permission (Owner/Editor).
        var ads = app.MapGroup("/ads").WithTags("Ads").RequireAuthorization();

        ads.MapGet("/", async (ISender sender, CancellationToken ct) => TypedResults.Ok(await sender.Send(new ListAdsQuery(), ct)));

        ads.MapPost("/{id:guid}/refresh", async (Guid id, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new RefreshAdCommand(id), ct)));

        ads.MapPost("/{id:guid}/status", async (Guid id, SetAdStatusRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new SetAdStatusCommand(id, body.Activate), ct)))
            .RequireAuthorization(TeamPolicies.Publish);

        ads.MapPatch("/{id:guid}", async (Guid id, UpdateAdRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new UpdateAdCommand(id, body.DailyBudget, body.EndDate, body.ClearEndDate), ct)))
            .RequireAuthorization(TeamPolicies.Publish);

        var analytics = app.MapGroup("/analytics").WithTags("Analytics").RequireAuthorization();

        analytics.MapGet("/", async (int? days, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetAnalyticsQuery(days ?? 30), ct)));

        analytics.MapPost("/refresh", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new RefreshInsightsCommand(), ct)));

        analytics.MapGet("/publications", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetPublicationReachQuery(), ct)));

        analytics.MapGet("/posts/{postId:guid}", async (Guid postId, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetPostInsightsQuery(postId), ct)));

        return app;
    }
}
