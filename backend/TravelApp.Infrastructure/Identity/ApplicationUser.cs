using Microsoft.AspNetCore.Identity;

namespace TravelApp.Infrastructure.Identity;

/// <summary>Credential record; its Id equals the domain <see cref="Domain.Users.User"/> Id.</summary>
public sealed class ApplicationUser : IdentityUser<Guid>;

public static class AppClaimTypes
{
    public const string AgencyId = "agency_id";
    /// <summary>"key" when a connected tool signed in with a personal access key.</summary>
    public const string AuthMethod = "auth_method";
    public const string AccessKeyId = "key_id";
    public const string AccessKeyName = "key_name";
    /// <summary>The key's <c>AccessScopes</c>, as a number.</summary>
    public const string Scopes = "key_scopes";
}
