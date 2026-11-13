using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Application.Features.Publications;

/// <summary>Converts wall-clock times typed in the agency's time zone (Settings → Preferences) to UTC.</summary>
internal static class AgencyTime
{
    public static async Task<DateTimeOffset> ToUtcAsync(
        IApplicationDbContext db, Guid agencyId, DateTime local, string property, CancellationToken cancellationToken)
    {
        var zoneId = await db.Agencies.Where(a => a.Id == agencyId).Select(a => a.Preferences.TimeZone).SingleAsync(cancellationToken);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var wallClock = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(wallClock))
            throw new ValidationException([new ValidationFailure(property,
                $"{wallClock:yyyy-MM-dd HH:mm} doesn't exist in {zoneId} (clocks change that night). Pick another time.")]);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(wallClock, zone), TimeSpan.Zero);
    }
}
