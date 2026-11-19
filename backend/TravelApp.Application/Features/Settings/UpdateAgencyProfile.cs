using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.Settings;

/// <summary>Agency name and the contact details printed on posts.</summary>
public sealed record UpdateAgencyProfileCommand(
    string Name,
    string? Tagline,
    string? ContactPhone,
    string? WhatsAppNumber,
    string? Website,
    string? Email,
    string? City,
    // ISO 3166 code; "" clears it, null keeps the saved one (older clients don't send it).
    string? CountryCode = null) : IRequest<AgencyProfileDto>;

internal sealed class UpdateAgencyProfileValidator : AbstractValidator<UpdateAgencyProfileCommand>
{
    private const string PhonePattern = @"^\+?[0-9 ()\-]{6,40}$";

    public UpdateAgencyProfileValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Tagline).MaximumLength(150);
        RuleFor(x => x.ContactPhone).Matches(PhonePattern).WithMessage("Use digits, spaces, (), - and an optional leading +.")
            .When(x => !string.IsNullOrWhiteSpace(x.ContactPhone));
        RuleFor(x => x.WhatsAppNumber).Matches(PhonePattern).WithMessage("Use digits, spaces, (), - and an optional leading +.")
            .When(x => !string.IsNullOrWhiteSpace(x.WhatsAppNumber));
        RuleFor(x => x.Website).MaximumLength(200)
            .Must(BeWebsite).WithMessage("Use a website address like example.com or https://example.com.")
            .When(x => !string.IsNullOrWhiteSpace(x.Website));
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.CountryCode).Must(c => TravelApp.Domain.WhatsApp.WhatsAppLink.CallingCodes.ContainsKey(c!.Trim()))
            .WithMessage("Choose the agency's country from the list.").When(x => !string.IsNullOrWhiteSpace(x.CountryCode));
    }

    private static bool BeWebsite(string? value) => UpdateAgencyProfileHandler.NormalizeWebsite(value) is not null;
}

internal sealed class UpdateAgencyProfileHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<UpdateAgencyProfileCommand, AgencyProfileDto>
{
    public async Task<AgencyProfileDto> Handle(UpdateAgencyProfileCommand request, CancellationToken cancellationToken)
    {
        var agency = await db.Agencies.SingleOrDefaultAsync(a => a.Id == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Agency), currentUser.AgencyId);

        agency.UpdateProfile(
            request.Name,
            request.Tagline,
            request.ContactPhone,
            request.WhatsAppNumber,
            NormalizeWebsite(request.Website),
            request.Email,
            request.City,
            time.GetUtcNow(),
            request.CountryCode ?? agency.CountryCode);
        await db.SaveChangesAsync(cancellationToken);
        return AgencyProfileDto.From(agency);
    }

    /// <summary>"example.com" → "https://example.com"; null for anything that isn't an http(s) host.</summary>
    internal static string? NormalizeWebsite(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var candidate = value.Trim();
        if (!candidate.Contains("://", StringComparison.Ordinal)) candidate = $"https://{candidate}";
        return Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
               && uri.Host.Contains('.')
            ? uri.ToString().TrimEnd('/')
            : null;
    }
}
