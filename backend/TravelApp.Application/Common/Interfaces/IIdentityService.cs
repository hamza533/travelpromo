namespace TravelApp.Application.Common.Interfaces;

public sealed record IdentityFailure(string Code, string Description);

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

public interface IIdentityService
{
    /// <summary>
    /// Creates the credential record for <paramref name="userId"/>. The Identity store shares the
    /// application's unit of work, so this also saves any other pending changes atomically.
    /// Returns an empty list on success.
    /// </summary>
    Task<IReadOnlyList<IdentityFailure>> CreateUserAsync(Guid userId, string email, string password, CancellationToken cancellationToken);

    /// <summary>Returns the user id when the credentials are valid; counts failures toward lockout.</summary>
    Task<Guid?> CheckPasswordAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Returns an empty list on success; a wrong current password is reported as code "PasswordMismatch".</summary>
    Task<IReadOnlyList<IdentityFailure>> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken);

    /// <summary>Sets a new password without the old one (a removed member rejoining through an invitation).</summary>
    Task<IReadOnlyList<IdentityFailure>> SetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken);
}

/// <summary>Transactional email (team invitations). In development it goes to Mailpit.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string html, string text, CancellationToken cancellationToken);
}

public interface IJwtTokenService
{
    AccessToken CreateToken(Guid userId, string email, Guid agencyId, string role);
}
