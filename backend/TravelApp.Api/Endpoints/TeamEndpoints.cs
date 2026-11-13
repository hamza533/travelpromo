using MediatR;
using TravelApp.Api.Authorization;
using TravelApp.Application.Features.Team;
using TravelApp.Domain.Users;

namespace TravelApp.Api.Endpoints;

public sealed record ChangeRoleRequest(TeamRole Role);

public sealed record AcceptInvitationRequest(string FullName, string Password);

public static class TeamEndpoints
{
    public static IEndpointRouteBuilder MapTeamEndpoints(this IEndpointRouteBuilder app)
    {
        var team = app.MapGroup("/team").WithTags("Team").RequireAuthorization();

        team.MapGet("/", async (ISender sender, CancellationToken ct) => TypedResults.Ok(await sender.Send(new GetTeamQuery(), ct)));

        team.MapPost("/invitations", async (InviteMemberCommand command, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(command, ct)))
            .RequireAuthorization(TeamPolicies.ManageTeam);

        team.MapDelete("/invitations/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new RevokeInvitationCommand(id), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.ManageTeam);

        team.MapPut("/members/{userId:guid}/role", async (Guid userId, ChangeRoleRequest body, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new ChangeMemberRoleCommand(userId, body.Role), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.ManageTeam);

        team.MapDelete("/members/{userId:guid}", async (Guid userId, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new RemoveMemberCommand(userId), ct);
            return TypedResults.NoContent();
        }).RequireAuthorization(TeamPolicies.ManageTeam);

        // Public: the invite link itself is the credential.
        var invitations = app.MapGroup("/auth/invitations").WithTags("Auth").AllowAnonymous();

        invitations.MapGet("/{token}", async (string token, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new GetInvitationQuery(token), ct)));

        invitations.MapPost("/{token}/accept", async (string token, AcceptInvitationRequest body, ISender sender, CancellationToken ct) =>
            TypedResults.Ok(await sender.Send(new AcceptInvitationCommand(token, body.FullName, body.Password), ct)));

        return app;
    }
}
