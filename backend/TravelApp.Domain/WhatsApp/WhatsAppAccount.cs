using TravelApp.Domain.Common;

namespace TravelApp.Domain.WhatsApp;

public enum WhatsAppAccountMode
{
    /// <summary>Connected through Meta's signup popup; the number lives on the WhatsApp Business Platform only.</summary>
    EmbeddedSignup,
    /// <summary>Connected through the popup while staying on the WhatsApp Business phone app (both work side by side).</summary>
    Coexistence,
    /// <summary>Development: Meta's test number, configured on the server.</summary>
    DevConfig,
}

public enum WhatsAppAccountStatus
{
    Connected,
    Disconnected,
}

/// <summary>
/// The agency's WhatsApp Business number (one per agency). Messages are routed to the agency by
/// <see cref="PhoneNumberId"/>. The access token is stored encrypted.
/// </summary>
public sealed class WhatsAppAccount : Entity
{
    private WhatsAppAccount() { }

    public Guid AgencyId { get; private set; }
    public string? BusinessId { get; private set; }
    /// <summary>The WhatsApp Business account the number belongs to.</summary>
    public string WabaId { get; private set; } = null!;
    public string PhoneNumberId { get; private set; } = null!;
    public string DisplayPhoneNumber { get; private set; } = null!;
    public string? VerifiedName { get; private set; }
    public string? QualityRating { get; private set; }
    public string ProtectedAccessToken { get; private set; } = null!;
    public DateTimeOffset? TokenExpiresAt { get; private set; }
    /// <summary>The two-step verification PIN set when the number was registered (encrypted); needed to register it again.</summary>
    public string? ProtectedRegistrationPin { get; private set; }
    public WhatsAppAccountMode Mode { get; private set; }
    public WhatsAppAccountStatus Status { get; private set; }
    public string? LastError { get; private set; }
    public DateTimeOffset ConnectedAt { get; private set; }
    public Guid ConnectedByUserId { get; private set; }
    public DateTimeOffset? DisconnectedAt { get; private set; }
    /// <summary>Coexistence: when the one-time import of phone-app contacts and chat history was requested.</summary>
    public DateTimeOffset? HistorySyncedAt { get; private set; }
    public uint Version { get; private set; }

    public bool IsConnected => Status == WhatsAppAccountStatus.Connected;

    public static WhatsAppAccount Connect(Guid agencyId, Guid userId, DateTimeOffset now) =>
        new() { AgencyId = agencyId, ConnectedByUserId = userId, ConnectedAt = now, Status = WhatsAppAccountStatus.Disconnected };

    /// <summary>(Re)connects with a number; replaces whatever was connected before.</summary>
    public void Attach(WhatsAppAccountMode mode, string? businessId, string wabaId, string phoneNumberId, string displayPhoneNumber,
        string? verifiedName, string? qualityRating, string protectedAccessToken, DateTimeOffset? tokenExpiresAt, Guid userId, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(wabaId) || string.IsNullOrWhiteSpace(phoneNumberId))
            throw new DomainException("WhatsApp didn't say which number was connected. Try connecting again.");
        if (string.IsNullOrWhiteSpace(protectedAccessToken))
            throw new DomainException("WhatsApp didn't grant access. Try connecting again.");

        Mode = mode;
        BusinessId = Clean(businessId);
        WabaId = wabaId.Trim();
        PhoneNumberId = phoneNumberId.Trim();
        DisplayPhoneNumber = string.IsNullOrWhiteSpace(displayPhoneNumber) ? phoneNumberId.Trim() : displayPhoneNumber.Trim();
        VerifiedName = Clean(verifiedName);
        QualityRating = Clean(qualityRating);
        ProtectedAccessToken = protectedAccessToken;
        TokenExpiresAt = tokenExpiresAt;
        Status = WhatsAppAccountStatus.Connected;
        LastError = null;
        ConnectedAt = now;
        ConnectedByUserId = userId;
        DisconnectedAt = null;
        if (mode != WhatsAppAccountMode.Coexistence) HistorySyncedAt = null;
    }

    /// <summary>Stops receiving and sending. Conversations and messages are kept.</summary>
    public void Disconnect(DateTimeOffset now)
    {
        Status = WhatsAppAccountStatus.Disconnected;
        ProtectedAccessToken = string.Empty;
        DisconnectedAt = now;
    }

    public void SetRegistrationPin(string protectedPin) => ProtectedRegistrationPin = protectedPin;

    public void RecordError(string message) => LastError = message.Length > 300 ? message[..300] : message;

    public void ClearError() => LastError = null;

    public void MarkHistorySynced(DateTimeOffset now) => HistorySyncedAt = now;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
