using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Infrastructure.Identity;

namespace TravelApp.Api.Services;

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid UserId => GetGuidClaim(JwtRegisteredClaimNames.Sub);

    public Guid AgencyId => GetGuidClaim(AppClaimTypes.AgencyId);

    private Guid GetGuidClaim(string type) =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(type), out var value)
            ? value
            : throw new UnauthorizedException("Your session has ended. Please sign in again.");
}
