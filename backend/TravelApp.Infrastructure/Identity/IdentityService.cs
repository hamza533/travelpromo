using Microsoft.AspNetCore.Identity;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Infrastructure.Identity;

internal sealed class IdentityService(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn) : IIdentityService
{
    public async Task<IReadOnlyList<IdentityFailure>> CreateUserAsync(Guid userId, string email, string password, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser { Id = userId, UserName = email, Email = email };
        var result = await users.CreateAsync(user, password);
        return result.Succeeded ? [] : [.. result.Errors.Select(e => new IdentityFailure(e.Code, e.Description))];
    }

    public async Task<Guid?> CheckPasswordAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
            return null;

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        return result.Succeeded ? user.Id : null;
    }

    public async Task<IReadOnlyList<IdentityFailure>> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return [new IdentityFailure("UserNotFound", "The account no longer exists.")];

        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        return result.Succeeded ? [] : [.. result.Errors.Select(e => new IdentityFailure(e.Code, e.Description))];
    }

    public async Task<IReadOnlyList<IdentityFailure>> SetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return [new IdentityFailure("UserNotFound", "The account no longer exists.")];

        // Validate first so a weak password doesn't leave the account without one.
        foreach (var validator in users.PasswordValidators)
        {
            var check = await validator.ValidateAsync(users, user, newPassword);
            if (!check.Succeeded) return [.. check.Errors.Select(e => new IdentityFailure(e.Code, e.Description))];
        }
        if (await users.HasPasswordAsync(user)) await users.RemovePasswordAsync(user);
        var result = await users.AddPasswordAsync(user, newPassword);
        if (result.Succeeded) await users.SetLockoutEndDateAsync(user, null);
        return result.Succeeded ? [] : [.. result.Errors.Select(e => new IdentityFailure(e.Code, e.Description))];
    }
}
