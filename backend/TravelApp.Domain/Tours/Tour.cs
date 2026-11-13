using TravelApp.Domain.Common;

namespace TravelApp.Domain.Tours;

/// <summary>
/// A reusable tour package in the agency's catalog. Campaigns copy its details when they start, so
/// later edits to the tour never change content that was already generated.
/// </summary>
public sealed class Tour : Entity
{
    private Tour() { }

    public Guid AgencyId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Destination { get; private set; } = null!;
    public int DurationDays { get; private set; }
    public decimal PriceFrom { get; private set; }
    /// <summary>ISO 4217 code, e.g. USD.</summary>
    public string Currency { get; private set; } = null!;
    public PriceBasis PriceBasis { get; private set; }
    public string Itinerary { get; private set; } = null!;
    public List<string> Highlights { get; private set; } = [];
    public string? TargetAudience { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    /// <summary>The one-level folder it sits in within its section (null = unfiled).</summary>
    public Guid? FolderId { get; private set; }

    /// <summary>Organizing isn't editing: the item keeps its last-updated time.</summary>
    public void MoveToFolder(Guid? folderId) => FolderId = folderId;

    public static Tour Create(
        Guid agencyId,
        string title,
        string destination,
        int durationDays,
        decimal priceFrom,
        string currency,
        string itinerary,
        IEnumerable<string> highlights,
        string? targetAudience,
        DateTimeOffset now,
        PriceBasis priceBasis = PriceBasis.PerPerson)
    {
        var tour = new Tour { AgencyId = agencyId, CreatedAt = now };
        tour.Update(title, destination, durationDays, priceFrom, currency, itinerary, highlights, targetAudience, now, priceBasis);
        return tour;
    }

    public void Update(
        string title,
        string destination,
        int durationDays,
        decimal priceFrom,
        string currency,
        string itinerary,
        IEnumerable<string> highlights,
        string? targetAudience,
        DateTimeOffset now,
        PriceBasis priceBasis = PriceBasis.PerPerson)
    {
        if (!Enum.IsDefined(priceBasis)) throw new DomainException("Choose whether the price is per person or for the whole package.");
        if (durationDays < 1) throw new DomainException("A tour lasts at least one day.");
        if (priceFrom <= 0) throw new DomainException("The price must be above 0.");

        Title = title.Trim();
        Destination = destination.Trim();
        DurationDays = durationDays;
        PriceFrom = priceFrom;
        Currency = currency.Trim().ToUpperInvariant();
        PriceBasis = priceBasis;
        Itinerary = itinerary.Trim();
        Highlights = [.. highlights.Select(h => h.Trim()).Where(h => h.Length > 0)];
        TargetAudience = string.IsNullOrWhiteSpace(targetAudience) ? null : targetAudience.Trim();
        UpdatedAt = now;
    }
}
