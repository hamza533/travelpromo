using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Application.Features.Auth;

public sealed record LoginCommand(string Email, string Password) : IRequest<AuthResponse>;

internal sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

internal sealed class LoginHandler(
    IApplicationDbContext db,
    IIdentityService identity,
    IJwtTokenService tokens) : IRequestHandler<LoginCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var userId = await identity.CheckPasswordAsync(email, request.Password, cancellationToken)
            ?? throw new UnauthorizedException("Invalid email or password.");

        var user = await db.AgencyUsers.AsNoTracking().SingleAsync(u => u.Id == userId, cancellationToken);
        // Same message as a wrong password: don't reveal which accounts exist or were removed.
        if (!user.IsActive) throw new UnauthorizedException("Invalid email or password.");
        return AuthResponse.Issue(user, tokens);
    }
}
