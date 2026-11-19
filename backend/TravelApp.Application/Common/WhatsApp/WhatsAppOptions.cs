namespace TravelApp.Application.Common.WhatsApp;

/// <summary>Server settings for the WhatsApp Business Platform (section "WhatsApp").</summary>
public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    /// <summary>Graph version for WhatsApp calls (kept apart from the Facebook/Instagram one).</summary>
    public string GraphVersion { get; init; } = "v24.0";

    /// <summary>The shared word Meta repeats back when the callback address is registered.</summary>
    public string? WebhookVerifyToken { get; init; }

    /// <summary>The app id the signup popup runs under (same Meta app as Facebook Login).</summary>
    public string? AppId { get; init; }

    /// <summary>Facebook Login for Business configuration of the "WhatsApp Embedded Signup" kind; empty = signup not set up.</summary>
    public string? SignupConfigId { get; init; }

    /// <summary>Seconds to wait after a customer message before the assistant answers (bursts get one reply).</summary>
    public int AssistantDebounceSeconds { get; init; } = 8;

    /// <summary>
    /// Meta's per-message prices in USD by country (ISO code), kept up to date by hand from Meta's rate
    /// card; shown as an estimate before a follow-up is sent. Missing = the app links to the rate card instead.
    /// </summary>
    public Dictionary<string, RateCard> Rates { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public string RateCardUrl { get; init; } = "https://business.whatsapp.com/products/platform-pricing#rates";

    public sealed class RateCard
    {
        public decimal? Marketing { get; init; }
        public decimal? Utility { get; init; }
    }

    /// <summary>Development: Meta's test number, connected from these values instead of the popup.</summary>
    public DevNumber Dev { get; init; } = new();

    public bool SignupAvailable => !string.IsNullOrWhiteSpace(AppId) && !string.IsNullOrWhiteSpace(SignupConfigId);

    public sealed class DevNumber
    {
        public string? WabaId { get; init; }
        public string? PhoneNumberId { get; init; }
        public string? AccessToken { get; init; }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(WabaId) && !string.IsNullOrWhiteSpace(PhoneNumberId) && !string.IsNullOrWhiteSpace(AccessToken);
    }
}
