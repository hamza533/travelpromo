using MediatR;
using TravelApp.Api.Authorization;
using TravelApp.Application.Features.BrandKits;

namespace TravelApp.Api.Endpoints;

public static class BrandKitEndpoints
{
    public static IEndpointRouteBuilder MapBrandKitEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/brand-kit").WithTags("Brand kit").RequireAuthorization();

        group.MapGet("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetBrandKitQuery(), ct)));

        group.MapPut("/", async (UpsertBrandKitCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.Edit);

        return app;
    }
}
