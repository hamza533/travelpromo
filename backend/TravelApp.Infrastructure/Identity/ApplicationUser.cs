using Microsoft.AspNetCore.Identity;

namespace TravelApp.Infrastructure.Identity;

/// <summary>Credential record; its Id equals the domain <see cref="Domain.Users.User"/> Id.</summary>
public sealed class ApplicationUser : IdentityUser<Guid>;

public static class AppClaimTypes
{
    public const string AgencyId = "agency_id";
}
