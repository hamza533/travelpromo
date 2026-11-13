using TravelApp.Domain.Common;

namespace TravelApp.Domain.Agencies;

/// <summary>
/// AI clips an agency used in one calendar month (UTC). Clips are reserved when a generation round
/// starts, so a round can never overspend the allowance, and the unused part of a reservation is
/// given back when the round reports how many clips were actually made.
/// </summary>
public sealed class AiVideoUsage : Entity
{
    private AiVideoUsage() { }

    public Guid AgencyId { get; private set; }
    /// <summary>First day of the month.</summary>
    public DateOnly Month { get; private set; }
    /// <summary>Reserved (in-flight) plus generated clips.</summary>
    public int ClipsUsed { get; private set; }
    public int ClipsGenerated { get; private set; }
    public int SecondsGenerated { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    public static DateOnly MonthOf(DateTimeOffset now) => new(now.UtcDateTime.Year, now.UtcDateTime.Month, 1);

    public static AiVideoUsage For(Guid agencyId, DateOnly month, DateTimeOffset now) =>
        new() { AgencyId = agencyId, Month = new DateOnly(month.Year, month.Month, 1), UpdatedAt = now };

    public int Remaining(int limit) => Math.Max(0, limit - ClipsUsed);

    public void Reserve(int clips, int limit, DateTimeOffset now)
    {
        if (clips <= 0) throw new DomainException("Reserve at least one clip.");
        if (ClipsUsed + clips > limit)
            throw new DomainException($"This month's AI clip allowance is used up ({ClipsUsed} of {limit}). Pick another footage option, or raise the limit in Preferences.");
        ClipsUsed += clips;
        UpdatedAt = now;
    }

    /// <summary>Clips that were made stay counted; the rest of the reservation is released.</summary>
    public void Settle(int reserved, int generated, int seconds, DateTimeOffset now)
    {
        if (reserved < 0 || generated < 0 || seconds < 0) throw new DomainException("Usage can't be negative.");
        var made = Math.Min(generated, reserved);
        ClipsUsed = Math.Max(0, ClipsUsed - (reserved - made));
        ClipsGenerated += made;
        SecondsGenerated += seconds;
        UpdatedAt = now;
    }
}
