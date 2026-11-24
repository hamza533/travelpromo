using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.AccessKeys;
using TravelApp.Infrastructure.Identity;

namespace TravelApp.Infrastructure.Security;

public static class AccessKeyAuthentication
{
    /// <summary>Picks the access-key or the JWT check per request.</summary>
    public const string SelectorScheme = "TravelApp";
    public const string Scheme = "AccessKey";
    public const string AuthMethodKey = "key";

    /// <summary>The key from "Authorization: Bearer tp_…", or null.</summary>
    public static string? KeyFrom(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
        var value = header["Bearer ".Length..].Trim();
        return value.StartsWith(AccessKey.KeyPrefix, StringComparison.Ordinal) ? value : null;
    }
}

/// <summary>
/// Signs in a connected tool by its personal access key: the same "sub"/"agency_id" claims as the
/// app's sign-in (so the per-request membership and role check still applies), plus the key's id,
/// name and scopes. Revoked or expired keys, and malformed ones, get a 401.
/// </summary>
internal sealed class AccessKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IApplicationDbContext db,
    TimeProvider time) : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var key = AccessKeyAuthentication.KeyFrom(Request);
        if (key is null) return AuthenticateResult.NoResult();
        if (!AccessKey.LooksLikeKey(key)) return AuthenticateResult.Fail("That access key isn't valid.");

        var hash = AccessKey.Hash(key);
        var stored = await db.AccessKeys.SingleOrDefaultAsync(k => k.SecretHash == hash, Context.RequestAborted);
        var now = time.GetUtcNow();
        if (stored is null || !stored.IsActive(now))
            return AuthenticateResult.Fail("This access key isn't valid any more. Create a new one in Settings → Connected tools.");

        // A key never does more than its maker's current role allows (an Owner's publishing key
        // loses that when they become an Editor); a removed member's keys stop working.
        var role = await db.AgencyUsers.AsNoTracking()
            .Where(u => u.Id == stored.UserId && u.AgencyId == stored.AgencyId && u.RemovedAt == null)
            .Select(u => (TravelApp.Domain.Users.TeamRole?)u.Role)
            .SingleOrDefaultAsync(Context.RequestAborted);
        if (role is null)
            return AuthenticateResult.Fail("The person who created this access key is no longer on the team.");
        var scopes = stored.Scopes & AccessKey.AllowedFor(role.Value);

        if (stored.Touch(now))
        {
            try { await db.SaveChangesAsync(Context.RequestAborted); }
            catch (DbUpdateException ex) { Logger.LogDebug(ex, "Recording key use failed"); }
        }

        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, stored.UserId.ToString()),
            new(AppClaimTypes.AgencyId, stored.AgencyId.ToString()),
            new(AppClaimTypes.AuthMethod, AccessKeyAuthentication.AuthMethodKey),
            new(AppClaimTypes.AccessKeyId, stored.Id.ToString()),
            new(AppClaimTypes.AccessKeyName, stored.Name),
            new(AppClaimTypes.Scopes, ((int)scopes).ToString(CultureInfo.InvariantCulture)),
        ];
        var identity = new ClaimsIdentity(claims, AccessKeyAuthentication.Scheme, JwtRegisteredClaimNames.Sub, null);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), AccessKeyAuthentication.Scheme));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }
}
