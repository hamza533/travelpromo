using TravelApp.Application.Common.Interfaces;
using TravelApp.Infrastructure.Security;

namespace TravelApp.Api.Endpoints;

public static class UploadEndpoints
{
    public static IEndpointRouteBuilder MapUploadEndpoints(this IEndpointRouteBuilder app)
    {
        // The app asks for a pass (through its own proxy), then uploads the file straight to the API.
        // An empty answer means "upload through the app as usual" (local development).
        app.MapPost("/uploads/pass", (ICurrentUser user, UploadPassIssuer issuer) => TypedResults.Ok(issuer.Issue(user.UserId, user.AgencyId)))
            .WithTags("Uploads")
            .RequireAuthorization();
        return app;
    }
}
