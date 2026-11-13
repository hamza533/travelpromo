using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Application.Features.BrandKits;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Media;

namespace TravelApp.Application.Features.Settings;

/// <summary>Stores a new logo (PNG/JPEG/WebP, ≤ 2 MB) and replaces the previous upload.</summary>
public sealed record UploadLogoCommand(Stream Content, long Length) : IRequest<BrandKitDto>;

internal sealed class UploadLogoHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IMediaStorage storage,
    StorageQuota quota,
    TimeProvider time) : IRequestHandler<UploadLogoCommand, BrandKitDto>
{
    public const long MaxBytes = 2 * 1024 * 1024;

    public async Task<BrandKitDto> Handle(UploadLogoCommand request, CancellationToken cancellationToken)
    {
        if (request.Length <= 0) throw Invalid("Choose an image file.");
        if (request.Length > MaxBytes) throw Invalid("The logo must be 2 MB or smaller.");

        // Small enough to buffer; lets us sniff the real type instead of trusting the file name.
        using var buffer = new MemoryStream();
        await request.Content.CopyToAsync(buffer, cancellationToken);
        var (contentType, extension) = Sniff(buffer.GetBuffer().AsSpan(0, (int)buffer.Length))
            ?? throw Invalid("Use a PNG, JPEG or WebP image.");

        var agencyId = currentUser.AgencyId;
        await quota.EnsureCanStoreAsync(agencyId, buffer.Length, cancellationToken);

        var kit = await db.BrandKits.SingleOrDefaultAsync(b => b.AgencyId == agencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(BrandKit), agencyId);

        buffer.Position = 0;
        var stored = await storage.SaveAsync(agencyId, MediaKind.Logo, buffer, extension, cancellationToken);
        var now = time.GetUtcNow();

        try
        {
            var file = MediaFile.Create(agencyId, MediaKind.Logo, stored.RelativePath, contentType, stored.SizeBytes, null, null, now);
            db.MediaFiles.Add(file);

            var previousId = kit.SetLogo(file.Id, storage.GetPublicUrl(stored.RelativePath), now);
            var previous = previousId is { } id ? await db.MediaFiles.SingleOrDefaultAsync(f => f.Id == id, cancellationToken) : null;
            if (previous is not null) db.MediaFiles.Remove(previous);

            await db.SaveChangesAsync(cancellationToken);
            if (previous is not null) await storage.DeleteAsync(previous.RelativePath, CancellationToken.None);
        }
        catch
        {
            // Don't leave an untracked file behind (it wouldn't count toward the quota).
            await storage.DeleteAsync(stored.RelativePath, CancellationToken.None);
            throw;
        }

        var agencyName = await db.Agencies.Where(a => a.Id == agencyId).Select(a => a.Name).SingleAsync(cancellationToken);
        return BrandKitDto.From(kit, agencyName, storage.GetAppUrl(stored.RelativePath));
    }

    private static (string ContentType, string Extension)? Sniff(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return ("image/png", "png");
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return ("image/jpeg", "jpg");
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8)) return ("image/webp", "webp");
        return null;
    }

    private static ValidationException Invalid(string message) => new([new ValidationFailure("file", message)]);
}

/// <summary>Removes the logo; videos fall back to the agency name.</summary>
public sealed record RemoveLogoCommand : IRequest<BrandKitDto>;

internal sealed class RemoveLogoHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<RemoveLogoCommand, BrandKitDto>
{
    public async Task<BrandKitDto> Handle(RemoveLogoCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var kit = await db.BrandKits.SingleOrDefaultAsync(b => b.AgencyId == agencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(BrandKit), agencyId);

        var previousId = kit.RemoveLogo(time.GetUtcNow());
        var previous = previousId is { } id ? await db.MediaFiles.SingleOrDefaultAsync(f => f.Id == id, cancellationToken) : null;
        if (previous is not null) db.MediaFiles.Remove(previous);

        await db.SaveChangesAsync(cancellationToken);
        if (previous is not null) await storage.DeleteAsync(previous.RelativePath, CancellationToken.None);

        var agencyName = await db.Agencies.Where(a => a.Id == agencyId).Select(a => a.Name).SingleAsync(cancellationToken);
        return BrandKitDto.From(kit, agencyName, null);
    }
}
