namespace TravelApp.Domain.Campaigns;

/// <summary>Where a campaign's video footage comes from.</summary>
public enum SourcingMode
{
    /// <summary>Royalty-free stock (Pixabay photos and videos) only.</summary>
    StockOnly,
    /// <summary>Only the agency's own uploads from the media library.</summary>
    UserOnly,
    /// <summary>The agency's best-matching uploads first; stock fills the remaining scenes.</summary>
    HybridBlend,
    /// <summary>
    /// Paid AI-generated clips (Gemini Omni) open each video; stock fills the remaining scenes and
    /// replaces any clip that couldn't be made. Needs the agency's opt-in and monthly allowance.
    /// </summary>
    AiGenerated,
}
