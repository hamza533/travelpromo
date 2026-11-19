namespace TravelApp.Application.Common.Interfaces;

/// <summary>Which number sends, and the (decrypted) access it sends with.</summary>
public sealed record WhatsAppSender(string PhoneNumberId, string AccessToken);

/// <summary>
/// Who receives: the phone number (international digits) when WhatsApp shared it, otherwise the
/// customer's business-scoped user id.
/// </summary>
public sealed record WhatsAppRecipient(string? Phone, string UserId);

public sealed record WhatsAppPhoneInfo(string DisplayPhoneNumber, string? VerifiedName, string? QualityRating);

public sealed record WhatsAppMedia(byte[] Bytes, string MimeType);

/// <summary>The WhatsApp Business Platform (Cloud API). Errors surface as <see cref="Exceptions.UpstreamServiceException"/>.</summary>
public interface IWhatsAppClient
{
    /// <summary>Returns WhatsApp's message id.</summary>
    Task<string> SendTextAsync(WhatsAppSender sender, WhatsAppRecipient to, string text, CancellationToken ct);

    /// <summary>A picture by public URL, with an optional caption. Returns WhatsApp's message id.</summary>
    Task<string> SendImageAsync(WhatsAppSender sender, WhatsAppRecipient to, string imageUrl, string? caption, CancellationToken ct);

    /// <summary>An approved template (follow-ups outside the 24-hour window). Returns WhatsApp's message id.</summary>
    Task<string> SendTemplateAsync(WhatsAppSender sender, WhatsAppRecipient to, string templateName, string language, IReadOnlyList<string> bodyParameters, CancellationToken ct);

    /// <summary>Blue ticks for the customer's message, optionally with a "typing…" indicator.</summary>
    Task MarkReadAsync(WhatsAppSender sender, string wamid, bool showTyping, CancellationToken ct);

    Task<WhatsAppMedia> DownloadMediaAsync(string mediaId, string accessToken, CancellationToken ct);

    // ── Connecting a number ──────────────────────────────────────────────────

    /// <summary>Exchanges the signup popup's one-time code for the business's access token.</summary>
    Task<(string AccessToken, DateTimeOffset? ExpiresAt)> ExchangeSignupCodeAsync(string code, CancellationToken ct);

    Task<WhatsAppPhoneInfo> GetPhoneNumberAsync(string phoneNumberId, string accessToken, CancellationToken ct);

    /// <summary>Starts (or stops) delivery of the business account's messages to this app.</summary>
    Task SubscribeAppAsync(string wabaId, string accessToken, CancellationToken ct);
    Task UnsubscribeAppAsync(string wabaId, string accessToken, CancellationToken ct);

    /// <summary>Activates a newly connected number for sending (not for phone-app numbers).</summary>
    Task RegisterNumberAsync(string phoneNumberId, string accessToken, string pin, CancellationToken ct);

    /// <summary>Coexistence: asks WhatsApp to import phone-app contacts and chat history (each allowed once).</summary>
    Task RequestPhoneAppSyncAsync(string phoneNumberId, string accessToken, CancellationToken ct);

    // ── Templates (follow-ups) ───────────────────────────────────────────────

    /// <summary>Submits a template for Meta's approval; returns its id.</summary>
    Task<string> CreateTemplateAsync(string wabaId, string accessToken, string name, string category, string language, string body,
        IReadOnlyList<string> exampleParameters, CancellationToken ct);
}
