using MediatR;
using TravelApp.Application.Features.Account;

namespace TravelApp.Api.Endpoints;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/account").WithTags("Account").RequireAuthorization();

        group.MapGet("/", async (ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetAccountQuery(), ct)));

        group.MapPut("/", async (UpdateAccountCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)));

        group.MapPost("/password", async (ChangePasswordCommand command, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(command, ct);
            return TypedResults.NoContent();
        });

        return app;
    }
}
