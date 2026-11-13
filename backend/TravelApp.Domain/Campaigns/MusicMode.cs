namespace TravelApp.Domain.Campaigns;

/// <summary>How a campaign's Reels get their soundtrack.</summary>
public enum MusicMode
{
    /// <summary>The agency's track matching each idea's mood, else a built-in track for that mood.</summary>
    Auto,
    /// <summary>One track the agency chose.</summary>
    Track,
    /// <summary>Silent videos.</summary>
    None,
}
