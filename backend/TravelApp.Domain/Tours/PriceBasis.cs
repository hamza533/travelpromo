namespace TravelApp.Domain.Tours;

/// <summary>What a tour's price covers. Posts state it, so customers aren't misled.</summary>
public enum PriceBasis
{
    /// <summary>"From $899 per person" (the default: how most tours are priced).</summary>
    PerPerson,
    /// <summary>"$1,800 for the whole package" (private tours, family or group packages).</summary>
    Total,
}
