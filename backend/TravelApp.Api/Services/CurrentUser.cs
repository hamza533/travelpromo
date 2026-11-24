using System.Globalization;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.AccessKeys;
using TravelApp.Infrastructure.Identity;

namespace TravelApp.Api.Services;

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid UserId => GetGuidClaim(JwtRegisteredClaimNames.Sub);

    public Guid AgencyId => GetGuidClaim(AppClaimTypes.AgencyId);

    public Guid? AccessKeyId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(AppClaimTypes.AccessKeyId), out var id) ? id : null;

    public string? AccessKeyName => accessor.HttpContext?.User.FindFirstValue(AppClaimTypes.AccessKeyName);

    public AccessScopes KeyScopes =>
        AccessKeyId is null
            ? AccessScopes.Read | AccessScopes.Drafts | AccessScopes.Schedule | AccessScopes.Publish
            : int.TryParse(accessor.HttpContext?.User.FindFirstValue(AppClaimTypes.Scopes), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)
                ? (AccessScopes)s
                : AccessScopes.None;

    private Guid GetGuidClaim(string type) =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(type), out var value)
            ? value
            : throw new UnauthorizedException("Your session has ended. Please sign in again.");
}
