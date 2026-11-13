using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Users;

namespace TravelApp.Application.Features.Auth;

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    Guid UserId,
    Guid AgencyId,
    string Email,
    string FullName,
    TeamRole Role)
{
    /// <summary>Issues a token for the member and wraps it with their profile.</summary>
    public static AuthResponse Issue(User user, IJwtTokenService tokens)
    {
        var token = tokens.CreateToken(user.Id, user.Email, user.AgencyId, user.Role.ToString());
        return new AuthResponse(token.Token, token.ExpiresAt, user.Id, user.AgencyId, user.Email, user.FullName, user.Role);
    }
}
