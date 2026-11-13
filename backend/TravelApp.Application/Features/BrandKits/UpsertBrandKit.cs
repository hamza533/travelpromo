using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Validation;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.BrandKits;

/// <summary>Replaces the caller's agency colors and Google Font family (the logo has its own upload slice).</summary>
public sealed record UpsertBrandKitCommand(
    string PrimaryColor,
    string SecondaryColor,
    string AccentColor,
    string FontFamily) : IRequest<BrandKitDto>;

internal sealed class UpsertBrandKitValidator : AbstractValidator<UpsertBrandKitCommand>
{
    public UpsertBrandKitValidator()
    {
        RuleFor(x => x.PrimaryColor).NotEmpty().Matches(ValidationRules.HexColorPattern).WithMessage("Use #RRGGBB.");
        RuleFor(x => x.SecondaryColor).NotEmpty().Matches(ValidationRules.HexColorPattern).WithMessage("Use #RRGGBB.");
        RuleFor(x => x.AccentColor).NotEmpty().Matches(ValidationRules.HexColorPattern).WithMessage("Use #RRGGBB.");
        RuleFor(x => x.FontFamily).NotEmpty().MaximumLength(100)
            .Matches("^[A-Za-z0-9 ]+$").WithMessage("Use a Google Fonts family name, e.g. 'Playfair Display'.");
    }
}

internal sealed class UpsertBrandKitHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<UpsertBrandKitCommand, BrandKitDto>
{
    public async Task<BrandKitDto> Handle(UpsertBrandKitCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var kit = await db.BrandKits.SingleOrDefaultAsync(b => b.AgencyId == currentUser.AgencyId, cancellationToken);
        if (kit is null)
        {
            kit = BrandKit.CreateDefault(currentUser.AgencyId, now);
            db.BrandKits.Add(kit);
        }

        kit.Update(request.PrimaryColor, request.SecondaryColor, request.AccentColor, request.FontFamily, now);
        await db.SaveChangesAsync(cancellationToken);

        var agencyName = await db.Agencies.Where(a => a.Id == currentUser.AgencyId).Select(a => a.Name).SingleAsync(cancellationToken);
        return BrandKitDto.From(kit, agencyName, await BrandLogo.AppUrlAsync(db, storage, kit, cancellationToken));
    }
}
