using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Users;

namespace TravelApp.Application.Features.Auth;

/// <summary>Signs up a new agency together with its first user and a default brand kit.</summary>
/// <summary>
/// Whether anyone may sign up a new agency (section "Auth"). Demo servers turn it off: people join by invitation.
/// Off still allows the first agency on an empty database, from the server itself (the owner account).
/// </summary>
public sealed class SignUpOptions
{
    public const string SectionName = "Auth";
    public bool AllowRegistration { get; init; } = true;
}

/// <param name="FromServer">Set by the endpoint (never from the request body): the call came from the server itself (scripts/server/create-owner.sh).</param>
public sealed record RegisterCommand(string AgencyName, string FullName, string Email, string Password, bool FromServer = false) : IRequest<AuthResponse>;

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
    IOptions<SignUpOptions> signUp,
    TimeProvider time) : IRequestHandler<RegisterCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        // Closed sign-up still lets the very first agency in, from the server itself only (a fresh demo
        // server has no owner yet; nobody on the internet can claim it first).
        if (!signUp.Value.AllowRegistration && (!request.FromServer || await db.Agencies.AnyAsync(cancellationToken)))
            throw new ForbiddenException("New sign-ups are closed. Ask your agency's owner to invite you.");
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
