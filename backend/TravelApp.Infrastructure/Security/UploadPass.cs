using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TravelApp.Infrastructure.Identity;

namespace TravelApp.Infrastructure.Security;

/// <summary>
/// Where the browser sends file uploads (section "Uploads"). On Vercel the app's proxy accepts at most
/// 4.5 MB per request, so deployments set <see cref="DirectToApi"/>: the browser asks for an upload pass,
/// then posts the file straight to <see cref="PublicApiUrl"/> (CORS allows the app's address only).
/// </summary>
public sealed class UploadOptions
{
    public const string SectionName = "Uploads";

    public bool DirectToApi { get; init; }
    /// <summary>The API's public address, e.g. https://api.example.com (no /api suffix).</summary>
    public string? PublicApiUrl { get; init; }
}

/// <summary>
/// A short-lived pass that lets the browser upload files directly to the API. Same "sub"/"agency_id" as
/// the sign-in (so membership and role are re-checked on every request), its own audience (a pass is no
/// sign-in, and a sign-in is no pass), sent in its own header, and accepted on upload endpoints only
/// (<c>AccessKeyRequirementHandler</c>).
/// </summary>
public static class UploadPass
{
    public const string Scheme = "UploadPass";
    public const string Header = "X-Upload-Pass";
    public const string AuthMethod = "upload";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public static string AudienceFor(JwtOptions jwt) => $"{jwt.Audience}-upload";

    /// <summary>The pass from the request's header, or null.</summary>
    public static string? From(HttpRequest request) =>
        request.Headers[Header].ToString() is { Length: > 0 } value ? value : null;
}

public sealed record UploadPassDto(string? Pass, string? Url, DateTimeOffset? ExpiresAt);

public sealed class UploadPassIssuer(IOptions<JwtOptions> jwtOptions, IOptions<UploadOptions> uploadOptions, TimeProvider time)
{
    private readonly JsonWebTokenHandler _handler = new();

    /// <summary>A pass for the signed-in user, or an empty answer when uploads go through the app as usual.</summary>
    public UploadPassDto Issue(Guid userId, Guid agencyId)
    {
        var uploads = uploadOptions.Value;
        if (!uploads.DirectToApi || string.IsNullOrWhiteSpace(uploads.PublicApiUrl)) return new UploadPassDto(null, null, null);

        var jwt = jwtOptions.Value;
        var now = time.GetUtcNow();
        var expiresAt = now.Add(UploadPass.Lifetime);
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = UploadPass.AudienceFor(jwt),
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(AppClaimTypes.AgencyId, agencyId.ToString()),
                new Claim(AppClaimTypes.AuthMethod, UploadPass.AuthMethod),
            ]),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(jwt.GetSecurityKey(), SecurityAlgorithms.HmacSha256),
        });
        return new UploadPassDto(token, $"{uploads.PublicApiUrl.TrimEnd('/')}/api", expiresAt);
    }
}
