using TravelApp.Domain.Common;

namespace TravelApp.Domain.WhatsApp;

public enum MessageDirection
{
    Inbound,
    Outbound,
}

public enum MessageAuthor
{
    Customer,
    /// <summary>The AI assistant.</summary>
    Assistant,
    /// <summary>A team member in the inbox.</summary>
    Staff,
    /// <summary>Someone replying from the WhatsApp Business phone app (coexistence).</summary>
    PhoneApp,
    System,
}

/// <summary>Where a message is in its life. Delivery updates only move it forward (sent → delivered → read).</summary>
public enum MessageStatus
{
    Received,
    /// <summary>An assistant draft waiting for a team member to send, edit or discard it.</summary>
    Suggested,
    Pending,
    Sent,
    Delivered,
    Read,
    Failed,
    Discarded,
}

/// <summary>One WhatsApp message in a conversation, in either direction.</summary>
public sealed class WhatsAppMessage : Entity
{
    public const int MaxTextLength = 4096; // WhatsApp's limit for a text message

    private WhatsAppMessage() { }

    public Guid AgencyId { get; private set; }
    public Guid ConversationId { get; private set; }
    /// <summary>WhatsApp's message id ("wamid…"); null until an outgoing message is accepted.</summary>
    public string? Wamid { get; private set; }
    public MessageDirection Direction { get; private set; }
    public MessageAuthor Author { get; private set; }
    public Guid? AuthorUserId { get; private set; }
    /// <summary>text, image, audio, video, document, location, sticker, interactive, button, template, unsupported…</summary>
    public string Type { get; private set; } = "text";
    public string? Text { get; private set; }
    /// <summary>Voice notes: what was said, written out.</summary>
    public string? Transcript { get; private set; }
    public string? MediaId { get; private set; }
    public string? MediaMime { get; private set; }
    /// <summary>The stored copy of the media (downloaded within WhatsApp's short window).</summary>
    public Guid? MediaFileId { get; private set; }
    /// <summary>The ad or post the customer tapped, as WhatsApp sent it (JSON).</summary>
    public string? Referral { get; private set; }
    public MessageStatus Status { get; private set; }
    public string? ErrorMessage { get; private set; }
    public bool? Billable { get; private set; }
    public string? PricingCategory { get; private set; }
    /// <summary>The assistant's notes about a reply it wrote (JSON: intent, confidence, model…).</summary>
    public string? AiMeta { get; private set; }
    /// <summary>When WhatsApp says it was sent (inbound) or accepted (outbound).</summary>
    public DateTimeOffset SentAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The text shown in lists: the message, the transcript, or what kind of message it is.</summary>
    public string Preview => Text ?? Transcript ?? Type switch
    {
        "image" => "📷 Photo",
        "audio" => "🎤 Voice note",
        "video" => "🎬 Video",
        "document" => "📄 Document",
        "location" => "📍 Location",
        "sticker" => "Sticker",
        _ => "Message",
    };

    public static WhatsAppMessage Inbound(Guid agencyId, Guid conversationId, string wamid, string type, string? text,
        string? mediaId, string? mediaMime, string? referral, DateTimeOffset sentAt, DateTimeOffset now) => new()
    {
        AgencyId = agencyId,
        ConversationId = conversationId,
        Wamid = wamid,
        Direction = MessageDirection.Inbound,
        Author = MessageAuthor.Customer,
        Type = string.IsNullOrWhiteSpace(type) ? "unsupported" : type.Trim().ToLowerInvariant(),
        Text = Clip(text),
        MediaId = mediaId,
        MediaMime = mediaMime,
        Referral = referral,
        Status = MessageStatus.Received,
        SentAt = sentAt,
        CreatedAt = now,
        UpdatedAt = now,
    };

    /// <summary>A reply about to be sent (staff or assistant); becomes Sent or Failed once WhatsApp answers.</summary>
    public static WhatsAppMessage Outgoing(Guid agencyId, Guid conversationId, MessageAuthor author, Guid? userId, string text, DateTimeOffset now, string? aiMeta = null)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new DomainException("Write a message first.");
        if (text.Trim().Length > MaxTextLength) throw new DomainException($"WhatsApp messages are limited to {MaxTextLength} characters.");
        return new WhatsAppMessage
        {
            AgencyId = agencyId,
            ConversationId = conversationId,
            Direction = MessageDirection.Outbound,
            Author = author,
            AuthorUserId = userId,
            Type = "text",
            Text = text.Trim(),
            Status = MessageStatus.Pending,
            AiMeta = aiMeta,
            SentAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>An assistant draft for staff to approve (Suggest mode, or when a guardrail held it back).</summary>
    public static WhatsAppMessage Suggestion(Guid agencyId, Guid conversationId, string text, string? aiMeta, DateTimeOffset now)
    {
        var message = Outgoing(agencyId, conversationId, MessageAuthor.Assistant, null, text, now, aiMeta);
        message.Status = MessageStatus.Suggested;
        return message;
    }

    /// <summary>A reply typed on the WhatsApp phone app (coexistence), reported back as an echo.</summary>
    public static WhatsAppMessage PhoneAppEcho(Guid agencyId, Guid conversationId, string wamid, string type, string? text, DateTimeOffset sentAt, DateTimeOffset now) => new()
    {
        AgencyId = agencyId,
        ConversationId = conversationId,
        Wamid = wamid,
        Direction = MessageDirection.Outbound,
        Author = MessageAuthor.PhoneApp,
        Type = string.IsNullOrWhiteSpace(type) ? "text" : type.Trim().ToLowerInvariant(),
        Text = Clip(text),
        Status = MessageStatus.Sent,
        SentAt = sentAt,
        CreatedAt = now,
        UpdatedAt = now,
    };

    /// <summary>Staff send a suggestion, possibly edited; the author stays the assistant only if unchanged.</summary>
    public void ApproveSuggestion(string? editedText, Guid userId, DateTimeOffset now)
    {
        if (Status != MessageStatus.Suggested) throw new DomainException("This suggestion was already handled.");
        if (editedText is not null)
        {
            var clean = editedText.Trim();
            if (clean.Length == 0) throw new DomainException("Write a message first.");
            if (clean.Length > MaxTextLength) throw new DomainException($"WhatsApp messages are limited to {MaxTextLength} characters.");
            if (clean != Text)
            {
                Text = clean;
                Author = MessageAuthor.Staff;
            }
        }
        AuthorUserId = userId;
        Status = MessageStatus.Pending;
        SentAt = now;
        UpdatedAt = now;
    }

    /// <summary>An approved follow-up template (allowed after the 24-hour window, charged by Meta).</summary>
    public void MarkAsTemplate() => Type = "template";

    public void Discard(DateTimeOffset now)
    {
        if (Status != MessageStatus.Suggested) throw new DomainException("Only a suggestion can be discarded.");
        Status = MessageStatus.Discarded;
        UpdatedAt = now;
    }

    public void MarkSent(string wamid, DateTimeOffset now)
    {
        Wamid = wamid;
        if (Status is MessageStatus.Pending or MessageStatus.Failed) Status = MessageStatus.Sent;
        SentAt = now;
        UpdatedAt = now;
    }

    public void MarkFailed(string error, DateTimeOffset now)
    {
        Status = MessageStatus.Failed;
        ErrorMessage = error.Length > 300 ? error[..300] : error;
        UpdatedAt = now;
    }

    /// <summary>A delivery update from WhatsApp ("sent", "delivered", "read", "failed"). Never moves backwards.</summary>
    public void ApplyDeliveryStatus(string status, bool? billable, string? category, string? error, DateTimeOffset now)
    {
        var next = status?.Trim().ToLowerInvariant() switch
        {
            "sent" => MessageStatus.Sent,
            "delivered" => MessageStatus.Delivered,
            "read" => MessageStatus.Read,
            "failed" => MessageStatus.Failed,
            _ => (MessageStatus?)null,
        };
        if (next is null) return;
        if (next == MessageStatus.Failed)
        {
            Status = MessageStatus.Failed;
            ErrorMessage = string.IsNullOrWhiteSpace(error) ? "WhatsApp couldn't deliver this message." : (error.Length > 300 ? error[..300] : error);
        }
        else if (Status is MessageStatus.Pending or MessageStatus.Sent or MessageStatus.Delivered && next > Status)
        {
            Status = next.Value;
        }
        Billable = billable ?? Billable;
        PricingCategory = category ?? PricingCategory;
        UpdatedAt = now;
    }

    public void SetTranscript(string? transcript, DateTimeOffset now)
    {
        Transcript = Clip(transcript);
        UpdatedAt = now;
    }

    public void AttachStoredMedia(Guid mediaFileId, DateTimeOffset now)
    {
        MediaFileId = mediaFileId;
        UpdatedAt = now;
    }

    private static string? Clip(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim();
        return t.Length > MaxTextLength ? t[..MaxTextLength] : t;
    }
}
