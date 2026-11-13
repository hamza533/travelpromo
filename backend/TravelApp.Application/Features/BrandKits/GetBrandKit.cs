using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.BrandKits;

public sealed record BrandKitDto(
    string AgencyName,
    string? LogoUrl,
    string PrimaryColor,
    string SecondaryColor,
    string AccentColor,
    string FontFamily,
    DateTimeOffset UpdatedAt)
{
    /// <param name="logoUrl">From <see cref="BrandLogo"/>, never the address stored with the kit.</param>
    public static BrandKitDto From(BrandKit kit, string agencyName, string? logoUrl) =>
        new(agencyName, logoUrl, kit.PrimaryColor, kit.SecondaryColor, kit.AccentColor, kit.FontFamily, kit.UpdatedAt);
}

/// <summary>
/// The logo's address is built from its stored file each time: a saved absolute URL goes stale as
/// soon as the server's address changes (e.g. a new tunnel), which broke every render.
/// </summary>
internal static class BrandLogo
{
    public static async Task<string?> RelativePathAsync(IApplicationDbContext db, BrandKit kit, CancellationToken cancellationToken) =>
        kit.LogoMediaFileId is { } id
            ? await db.MediaFiles.AsNoTracking().Where(f => f.Id == id).Select(f => f.RelativePath).SingleOrDefaultAsync(cancellationToken)
            : null;

    /// <summary>Address the app's pages load the logo from.</summary>
    public static async Task<string?> AppUrlAsync(IApplicationDbContext db, IMediaStorage storage, BrandKit kit, CancellationToken cancellationToken) =>
        await RelativePathAsync(db, kit, cancellationToken) is { } path ? storage.GetAppUrl(path) : null;
}

public sealed record GetBrandKitQuery : IRequest<BrandKitDto>;

internal sealed class GetBrandKitHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage)
    : IRequestHandler<GetBrandKitQuery, BrandKitDto>
{
    public async Task<BrandKitDto> Handle(GetBrandKitQuery request, CancellationToken cancellationToken)
    {
        var result = await db.BrandKits.AsNoTracking()
            .Where(b => b.AgencyId == currentUser.AgencyId)
            .Join(db.Agencies, b => b.AgencyId, a => a.Id, (kit, agency) => new { kit, agency.Name })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Brand kit", currentUser.AgencyId);
        return BrandKitDto.From(result.kit, result.Name, await BrandLogo.AppUrlAsync(db, storage, result.kit, cancellationToken));
    }
}
