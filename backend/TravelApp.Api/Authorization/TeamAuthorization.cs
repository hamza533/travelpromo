using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Users;
using TravelApp.Infrastructure.Identity;

namespace TravelApp.Api.Authorization;

/// <summary>Endpoint policies by team role (see <see cref="TeamRoleRules"/>).</summary>
public static class TeamPolicies
{
    /// <summary>Create, delete, upload, change settings and connections (Owner, Editor).</summary>
    public const string Edit = "team:edit";
    /// <summary>Publish, schedule and create ads (Owner, Editor).</summary>
    public const string Publish = "team:publish";
    /// <summary>Invite, change roles, remove members (Owner).</summary>
    public const string ManageTeam = "team:manage";
    /// <summary>Choose the agency's own AI model and its API key — tied to billing (Owner).</summary>
    public const string ManageAi = "team:ai";
    /// <summary>Switch WhatsApp features on or off and connect a WhatsApp Business number (Owner).</summary>
    public const string ManageWhatsApp = "team:whatsapp";

    public static void AddTeamPolicies(this AuthorizationOptions options)
    {
        // Every authenticated endpoint also requires an *active* membership, checked against the
        // database so removing someone or changing their role takes effect immediately, not when
        // their JWT expires.
        options.DefaultPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(AccessKeyRequirement.Instance, new TeamRequirement("member", _ => true))
            .Build();
        options.AddPolicy(Edit, p => p.RequireAuthenticatedUser().AddRequirements(AccessKeyRequirement.Instance, new TeamRequirement("create, delete or change settings", r => r.CanEdit())));
        options.AddPolicy(Publish, p => p.RequireAuthenticatedUser().AddRequirements(AccessKeyRequirement.Instance, new TeamRequirement("publish, schedule or create ads", r => r.CanPublish())));
        options.AddPolicy(ManageTeam, p => p.RequireAuthenticatedUser().AddRequirements(AccessKeyRequirement.Instance, new TeamRequirement("manage the team", r => r.CanManageTeam())));
        options.AddPolicy(ManageAi, p => p.RequireAuthenticatedUser().AddRequirements(AccessKeyRequirement.Instance, new TeamRequirement("change the AI model", r => r.CanManageTeam())));
        options.AddPolicy(ManageWhatsApp, p => p.RequireAuthenticatedUser().AddRequirements(AccessKeyRequirement.Instance, new TeamRequirement("change the WhatsApp settings", r => r.CanManageTeam())));
    }
}

internal sealed record TeamRequirement(string Action, Func<TeamRole, bool> Allows) : IAuthorizationRequirement;

/// <summary>Loads the caller's membership once per request (cached in HttpContext.Items).</summary>
internal sealed class TeamRequirementHandler(IApplicationDbContext db, IHttpContextAccessor accessor) : AuthorizationHandler<TeamRequirement>
{
    public const string RoleItemKey = "team-role";

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, TeamRequirement requirement)
    {
        var http = accessor.HttpContext;
        if (http is null) return;

        if (!http.Items.TryGetValue(RoleItemKey, out var cached))
        {
            cached = await LoadRoleAsync(context.User);
            http.Items[RoleItemKey] = cached;
        }

        if (cached is TeamRole role && requirement.Allows(role))
            context.Succeed(requirement);
        else
            http.Items["team-denied"] = cached is TeamRole r
                ? $"Your role ({r}) can't {requirement.Action}. {(requirement.Allows(TeamRole.Editor) ? "Ask an owner or editor." : "Ask the team owner.")}"
                : "You're no longer a member of this team.";
    }

    private async Task<TeamRole?> LoadRoleAsync(ClaimsPrincipal user)
    {
        if (!Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)) return null;
        if (!Guid.TryParse(user.FindFirstValue(AppClaimTypes.AgencyId), out var agencyId)) return null;
        var member = await db.AgencyUsers.AsNoTracking()
            .Where(u => u.Id == userId && u.AgencyId == agencyId && u.RemovedAt == null)
            .Select(u => (TeamRole?)u.Role)
            .SingleOrDefaultAsync();
        return member;
    }
}

/// <summary>Turns authorization failures into ProblemDetails with a human reason instead of an empty 403.</summary>
internal sealed class TeamAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult result)
    {
        if (result.Forbidden)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Not allowed",
                Detail = context.Items["team-denied"] as string ?? "You don't have permission to do this.",
            });
            return;
        }
        await _default.HandleAsync(next, context, policy, result);
    }
}
