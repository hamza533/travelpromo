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

    /// <summary>
    /// Short code ("T4A21C") carried in WhatsApp chat links, so an incoming chat can be matched to
    /// the tour it's about. Derived from the id (md5, first 5 hex), the same way the migration
    /// backfilled existing tours; unique per agency.
    /// </summary>
    public string RefCode { get; private set; } = null!;

    // Details the WhatsApp assistant may quote (all optional).
    public List<string> Inclusions { get; private set; } = [];
    public List<string> Exclusions { get; private set; } = [];
    /// <summary>Free text, e.g. "Every Friday from Islamabad; 5 June, 12 June".</summary>
    public string? Departures { get; private set; }
    /// <summary>Anything else the assistant should know (pickup points, what to pack, child prices…).</summary>
    public string? AssistantNotes { get; private set; }

    public const int MaxListItems = 20;
    public const int MaxListItemLength = 200;
    public const int MaxDeparturesLength = 1000;
    public const int MaxAssistantNotesLength = 4000;

    public void UpdateAssistantDetails(IEnumerable<string>? inclusions, IEnumerable<string>? exclusions, string? departures, string? notes, DateTimeOffset now)
    {
        List<string> List(IEnumerable<string>? items, string what)
        {
            var clean = (items ?? []).Select(i => i.Trim()).Where(i => i.Length > 0).Distinct().ToList();
            if (clean.Count > MaxListItems) throw new DomainException($"At most {MaxListItems} {what}.");
            if (clean.Any(i => i.Length > MaxListItemLength)) throw new DomainException($"Keep each of the {what} under {MaxListItemLength} characters.");
            return clean;
        }

        var d = string.IsNullOrWhiteSpace(departures) ? null : departures.Trim();
        var n = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (d is { Length: > MaxDeparturesLength }) throw new DomainException("Keep the departures under 1,000 characters.");
        if (n is { Length: > MaxAssistantNotesLength }) throw new DomainException("Keep the notes for the assistant under 4,000 characters.");
        Inclusions = List(inclusions, "inclusions");
        Exclusions = List(exclusions, "exclusions");
        Departures = d;
        AssistantNotes = n;
        UpdatedAt = now;
    }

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
        tour.RefCode = RefCodeFor(tour.Id);
        tour.Update(title, destination, durationDays, priceFrom, currency, itinerary, highlights, targetAudience, now, priceBasis);
        return tour;
    }

    /// <summary>"T" + the first 5 hex digits of md5(id as lowercase text) — matches PostgreSQL's md5("Id"::text).</summary>
    public static string RefCodeFor(Guid id)
    {
        var hash = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(id.ToString("D")));
        return "T" + Convert.ToHexString(hash)[..5];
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
