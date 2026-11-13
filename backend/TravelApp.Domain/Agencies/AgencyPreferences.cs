using TravelApp.Domain.Common;

namespace TravelApp.Domain.Agencies;

public enum ToneOfVoice
{
    Friendly,
    Luxury,
    Adventurous,
    Professional,
}

/// <summary>Defaults applied to every generated post (stored with the agency).</summary>
public sealed class AgencyPreferences
{
    private AgencyPreferences() { }

    /// <summary>Language for captions and on-screen text, e.g. "English", "Urdu".</summary>
    public string CaptionLanguage { get; private set; } = null!;
    public ToneOfVoice ToneOfVoice { get; private set; }
    /// <summary>ISO 4217 code pre-selected for new tours.</summary>
    public string DefaultCurrency { get; private set; } = null!;
    /// <summary>IANA time zone used to schedule posts, e.g. "Asia/Karachi".</summary>
    public string TimeZone { get; private set; } = null!;
    /// <summary>Hashtags (without #) appended to every caption.</summary>
    public List<string> DefaultHashtags { get; private set; } = [];
    public string DefaultCallToAction { get; private set; } = null!;
    public bool UseEmojis { get; private set; }
    /// <summary>Opt-in for paid generative AI video (off by default).</summary>
    public bool AllowGenerativeVideo { get; private set; }
    /// <summary>Most AI clips the agency may generate per calendar month (UTC); caps the spend.</summary>
    public int MonthlyAiClipLimit { get; private set; } = DefaultMonthlyAiClipLimit;

    public const int DefaultMonthlyAiClipLimit = 30;
    public const int MaxMonthlyAiClipLimit = 500;

    public static AgencyPreferences CreateDefault() => new()
    {
        CaptionLanguage = "English",
        ToneOfVoice = ToneOfVoice.Friendly,
        DefaultCurrency = "USD",
        TimeZone = "UTC",
        DefaultCallToAction = "Book now",
    };

    public void Update(
        string captionLanguage,
        ToneOfVoice toneOfVoice,
        string defaultCurrency,
        string timeZone,
        IEnumerable<string> defaultHashtags,
        string defaultCallToAction,
        bool useEmojis,
        bool allowGenerativeVideo,
        int? monthlyAiClipLimit = null)
    {
        if (!IsKnownTimeZone(timeZone))
            throw new DomainException($"'{timeZone}' is not a known time zone.");
        if (monthlyAiClipLimit is { } limit && (limit < 0 || limit > MaxMonthlyAiClipLimit))
            throw new DomainException($"The monthly AI clip limit must be between 0 and {MaxMonthlyAiClipLimit}.");
        MonthlyAiClipLimit = monthlyAiClipLimit ?? MonthlyAiClipLimit;

        CaptionLanguage = captionLanguage.Trim();
        ToneOfVoice = toneOfVoice;
        DefaultCurrency = defaultCurrency.Trim().ToUpperInvariant();
        TimeZone = timeZone.Trim();
        DefaultHashtags = [.. defaultHashtags
            .Select(h => h.Trim().TrimStart('#').Replace(" ", string.Empty))
            .Where(h => h.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
        DefaultCallToAction = defaultCallToAction.Trim();
        UseEmojis = useEmojis;
        AllowGenerativeVideo = allowGenerativeVideo;
    }

    public static bool IsKnownTimeZone(string id) => TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out _);
}
