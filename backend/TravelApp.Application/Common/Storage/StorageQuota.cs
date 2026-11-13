using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Application.Common.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Quota for agencies without an override. Default 2 GB (≈ 50 full generation rounds).</summary>
    public long DefaultQuotaBytes { get; init; } = 2L * 1024 * 1024 * 1024;
}

public sealed record StorageUsage(long UsedBytes, long QuotaBytes)
{
    public long RemainingBytes => Math.Max(0, QuotaBytes - UsedBytes);
}

/// <summary>Rough sizes used to refuse work up front instead of failing halfway through a render.</summary>
public static class StorageEstimates
{
    public const long ReelBytes = 15L * 1024 * 1024;
    public const long ImageBytes = 600L * 1024;
    /// <summary>Carousels render up to five slides.</summary>
    public const int CarouselSlides = 5;

    /// <summary>One post of the format (a reel includes its thumbnail).</summary>
    public static long PostBytes(Domain.Posts.PostFormat format) => format switch
    {
        Domain.Posts.PostFormat.Reel => ReelBytes,
        Domain.Posts.PostFormat.Carousel => CarouselSlides * ImageBytes,
        _ => ImageBytes,
    };
}

/// <summary>
/// Storage accounting: usage is the sum of the agency's MediaFile rows. When an agency is out of
/// space new work is blocked (never silently deleted) until the user frees space.
/// </summary>
public sealed class StorageQuota(IApplicationDbContext db, IOptions<StorageOptions> options)
{
    public async Task<StorageUsage> GetUsageAsync(Guid agencyId, CancellationToken cancellationToken)
    {
        var used = await db.MediaFiles.Where(f => f.AgencyId == agencyId).SumAsync(f => (long?)f.SizeBytes, cancellationToken) ?? 0;
        var quota = await db.Agencies.Where(a => a.Id == agencyId).Select(a => a.StorageQuotaBytes).SingleAsync(cancellationToken)
            ?? options.Value.DefaultQuotaBytes;
        return new StorageUsage(used, quota);
    }

    /// <exception cref="StorageQuotaExceededException">Storing <paramref name="additionalBytes"/> would exceed the quota.</exception>
    public async Task EnsureCanStoreAsync(Guid agencyId, long additionalBytes, CancellationToken cancellationToken)
    {
        var usage = await GetUsageAsync(agencyId, cancellationToken);
        if (usage.UsedBytes + additionalBytes > usage.QuotaBytes)
            throw new StorageQuotaExceededException(usage.UsedBytes, usage.QuotaBytes, additionalBytes);
    }
}
