using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Users;

namespace TravelApp.Application.Features.Auth;

/// <summary>Signs up a new agency together with its first user and a default brand kit.</summary>
public sealed record RegisterCommand(string AgencyName, string FullName, string Email, string Password) : IRequest<AuthResponse>;

internal sealed class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public RegisterValidator()
    {
        RuleFor(x => x.AgencyName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        // Full password policy is enforced by Identity options; this catches the obvious case early.
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
    }
}

internal sealed class RegisterHandler(
    IApplicationDbContext db,
    IIdentityService identity,
    IJwtTokenService tokens,
    TimeProvider time) : IRequestHandler<RegisterCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.AgencyUsers.AnyAsync(u => u.Email == email, cancellationToken))
            throw new ConflictException("An account with this email already exists.");

        var now = time.GetUtcNow();
        var agency = Agency.Create(request.AgencyName, now);
        var user = User.Create(agency.Id, email, request.FullName, now);
        db.Agencies.Add(agency);
        db.BrandKits.Add(BrandKit.CreateDefault(agency.Id, now));
        db.AgencyUsers.Add(user);

        // Persists agency, brand kit, user and credentials in a single SaveChanges.
        var failures = await identity.CreateUserAsync(user.Id, email, request.Password, cancellationToken);
        if (failures.Count > 0)
        {
            throw new ValidationException(failures.Select(f => new ValidationFailure(
                f.Code.StartsWith("Password", StringComparison.Ordinal) ? nameof(request.Password) : nameof(request.Email),
                f.Description)));
        }

        return AuthResponse.Issue(user, tokens);
    }
}
