namespace TravelApp.Domain.Campaigns;

/// <summary>What a campaign's Reels are built from, stop by stop along the itinerary.</summary>
public enum ReelStyle
{
    /// <summary>Video clips; a stop without a fitting clip uses a matching photo.</summary>
    Videos,
    /// <summary>Whichever clip or photo matches each stop best.</summary>
    BestMatch,
    /// <summary>A photo slideshow (slow zoom and pan).</summary>
    Photos,
}
