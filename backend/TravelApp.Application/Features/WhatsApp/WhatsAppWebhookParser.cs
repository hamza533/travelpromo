using System.Globalization;
using System.Text.Json;

namespace TravelApp.Application.Features.WhatsApp;

/// <summary>Something WhatsApp told us about one of our numbers.</summary>
public abstract record WhatsAppEvent(string PhoneNumberId);

/// <summary>A customer's message. <see cref="UserId"/> is WhatsApp's business-scoped id; <see cref="Phone"/> may be missing.</summary>
public sealed record InboundMessageEvent(
    string PhoneNumberId,
    string UserId,
    string? Phone,
    string? ProfileName,
    string Wamid,
    DateTimeOffset SentAt,
    string Type,
    string? Text,
    string? MediaId,
    string? MediaMime,
    string? ReferralJson,
    string? ReferralSourceId,
    string? ReferralSourceType,
    string? CtwaClid) : WhatsAppEvent(PhoneNumberId);

/// <summary>Delivery update for a message we sent (sent / delivered / read / failed).</summary>
public sealed record StatusEvent(string PhoneNumberId, string Wamid, string Status, DateTimeOffset At, bool? Billable, string? Category, string? Error)
    : WhatsAppEvent(PhoneNumberId);

/// <summary>A reply typed on the WhatsApp Business phone app (coexistence numbers).</summary>
public sealed record EchoEvent(string PhoneNumberId, string UserId, string? Phone, string Wamid, DateTimeOffset SentAt, string Type, string? Text)
    : WhatsAppEvent(PhoneNumberId);

/// <summary>The customer's WhatsApp id changed (new number or username).</summary>
public sealed record UserIdChangedEvent(string PhoneNumberId, string PreviousUserId, string NewUserId) : WhatsAppEvent(PhoneNumberId);

/// <summary>The business removed this app from its WhatsApp account (or deleted it): stop using the number.</summary>
public sealed record AccountRemovedEvent(string WabaId) : WhatsAppEvent(string.Empty);

/// <summary>Meta approved or rejected a message template (field message_template_status_update; keyed by business account).</summary>
public sealed record TemplateStatusEvent(string WabaId, string? TemplateId, string? Name, string? Language, string Status, string? Reason)
    : WhatsAppEvent(string.Empty);

/// <summary>
/// Reads WhatsApp webhook payloads (object "whatsapp_business_account"). Unknown or partial items
/// are skipped rather than failing the whole delivery: Meta retries failed deliveries for days.
/// </summary>
public static class WhatsAppWebhookParser
{
    public static IReadOnlyList<WhatsAppEvent> Parse(JsonElement root)
    {
        var events = new List<WhatsAppEvent>();
        if (root.ValueKind != JsonValueKind.Object || Str(root, "object") != "whatsapp_business_account") return events;

        foreach (var entry in Array(root, "entry"))
        {
            var wabaId = Str(entry, "id") ?? string.Empty;
            foreach (var change in Array(entry, "changes"))
            {
                var field = Str(change, "field");
                if (!change.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Object) continue;

                if (field == "account_update" && Str(value, "event") is "PARTNER_REMOVED" or "ACCOUNT_DELETED")
                {
                    var waba = value.TryGetProperty("waba_info", out var info) ? Str(info, "waba_id") ?? wabaId : wabaId;
                    if (waba.Length > 0) events.Add(new AccountRemovedEvent(waba));
                    continue;
                }

                if (field == "message_template_status_update")
                {
                    var status = Str(value, "event");
                    if (status is not null)
                        events.Add(new TemplateStatusEvent(wabaId, Str(value, "message_template_id"), Str(value, "message_template_name"),
                            Str(value, "message_template_language"), status, Str(value, "reason")));
                    continue;
                }

                var phoneNumberId = value.TryGetProperty("metadata", out var meta) ? Str(meta, "phone_number_id") : null;
                if (phoneNumberId is null) continue;

                if (field == "messages")
                {
                    ParseMessages(value, phoneNumberId, events);
                    ParseStatuses(value, phoneNumberId, events);
                }
                else if (field == "smb_message_echoes")
                {
                    ParseEchoes(value, phoneNumberId, events);
                }
            }
        }
        return events;
    }

    private static void ParseMessages(JsonElement value, string phoneNumberId, List<WhatsAppEvent> events)
    {
        // Contacts carry the customer's profile name and ids; match them to messages by id.
        var contacts = Array(value, "contacts").ToList();
        foreach (var message in Array(value, "messages"))
        {
            var wamid = Str(message, "id");
            var type = Str(message, "type") ?? "unsupported";
            var phone = Str(message, "from");
            var userId = Str(message, "from_user_id");
            var contact = contacts.FirstOrDefault(c => (userId is not null && Str(c, "user_id") == userId) || (phone is not null && Str(c, "wa_id") == phone));
            if (contact.ValueKind == JsonValueKind.Undefined && contacts.Count == 1) contact = contacts[0];
            userId ??= contact.ValueKind == JsonValueKind.Object ? Str(contact, "user_id") : null;
            phone ??= contact.ValueKind == JsonValueKind.Object ? Str(contact, "wa_id") : null;
            var name = contact.ValueKind == JsonValueKind.Object && contact.TryGetProperty("profile", out var profile) ? Str(profile, "name") : null;

            if (type == "system" && message.TryGetProperty("system", out var system))
            {
                var previous = Str(system, "previous_user_id") ?? phone;
                var next = Str(system, "user_id") ?? Str(system, "wa_id") ?? Str(system, "new_wa_id");
                if (previous is not null && next is not null) events.Add(new UserIdChangedEvent(phoneNumberId, previous, next));
                continue;
            }
            // Reactions and deleted/unsupported placeholders don't need a reply or a row.
            if (wamid is null || type is "reaction" || (userId ?? phone) is null) continue;

            var (text, mediaId, mime) = Content(message, type);
            string? referralJson = null, sourceId = null, sourceType = null, clid = null;
            if (message.TryGetProperty("referral", out var referral) && referral.ValueKind == JsonValueKind.Object)
            {
                referralJson = referral.GetRawText();
                sourceId = Str(referral, "source_id");
                sourceType = Str(referral, "source_type");
                clid = Str(referral, "ctwa_clid");
            }

            events.Add(new InboundMessageEvent(phoneNumberId, (userId ?? phone)!, phone, name, wamid, Time(message), type, text, mediaId, mime,
                referralJson, sourceId, sourceType, clid));
        }
    }

    private static void ParseStatuses(JsonElement value, string phoneNumberId, List<WhatsAppEvent> events)
    {
        foreach (var status in Array(value, "statuses"))
        {
            var wamid = Str(status, "id");
            var state = Str(status, "status");
            if (wamid is null || state is null) continue;
            bool? billable = null;
            string? category = null;
            if (status.TryGetProperty("pricing", out var pricing) && pricing.ValueKind == JsonValueKind.Object)
            {
                if (pricing.TryGetProperty("billable", out var b) && b.ValueKind is JsonValueKind.True or JsonValueKind.False) billable = b.GetBoolean();
                category = Str(pricing, "category");
            }
            var error = Array(status, "errors").Select(e => Str(e, "message") ?? Str(e, "title")).FirstOrDefault(m => m is not null);
            events.Add(new StatusEvent(phoneNumberId, wamid, state, Time(status), billable, category, error));
        }
    }

    private static void ParseEchoes(JsonElement value, string phoneNumberId, List<WhatsAppEvent> events)
    {
        foreach (var echo in Array(value, "message_echoes"))
        {
            var wamid = Str(echo, "id");
            var to = Str(echo, "to");
            var userId = Str(echo, "to_user_id") ?? to;
            if (wamid is null || userId is null) continue;
            var type = Str(echo, "type") ?? "text";
            var (text, _, _) = Content(echo, type);
            events.Add(new EchoEvent(phoneNumberId, userId, to, wamid, Time(echo), type, text));
        }
    }

    /// <summary>The readable text of a message, plus its media id and type when it has one.</summary>
    private static (string? Text, string? MediaId, string? Mime) Content(JsonElement message, string type)
    {
        if (!message.TryGetProperty(type, out var body) || body.ValueKind != JsonValueKind.Object)
            return (null, null, null);
        return type switch
        {
            "text" => (Str(body, "body"), null, null),
            "image" or "video" or "document" or "sticker" => (Str(body, "caption"), Str(body, "id"), Str(body, "mime_type")),
            "audio" => (null, Str(body, "id"), Str(body, "mime_type")),
            "button" => (Str(body, "text"), null, null),
            "interactive" => (
                body.TryGetProperty("button_reply", out var br) ? Str(br, "title")
                : body.TryGetProperty("list_reply", out var lr) ? Str(lr, "title") : null, null, null),
            "location" => (Location(body), null, null),
            _ => (null, null, null),
        };
    }

    private static string? Location(JsonElement body)
    {
        var name = Str(body, "name") ?? Str(body, "address");
        var lat = body.TryGetProperty("latitude", out var la) && la.ValueKind == JsonValueKind.Number ? la.GetDouble().ToString("0.#####", CultureInfo.InvariantCulture) : null;
        var lon = body.TryGetProperty("longitude", out var lo) && lo.ValueKind == JsonValueKind.Number ? lo.GetDouble().ToString("0.#####", CultureInfo.InvariantCulture) : null;
        var coords = lat is not null && lon is not null ? $"{lat}, {lon}" : null;
        return (name, coords) switch
        {
            (null, null) => null,
            (null, _) => $"📍 {coords}",
            (_, null) => $"📍 {name}",
            _ => $"📍 {name} ({coords})",
        };
    }

    private static DateTimeOffset Time(JsonElement item)
    {
        var raw = Str(item, "timestamp");
        return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : DateTimeOffset.UtcNow;
    }

    private static string? Str(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var v)
            ? v.ValueKind switch
            {
                JsonValueKind.String => string.IsNullOrWhiteSpace(v.GetString()) ? null : v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                _ => null,
            }
            : null;

    private static IEnumerable<JsonElement> Array(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray()
            : [];
}
