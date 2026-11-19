using TravelApp.Domain.Common;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Domain.Agencies;

/// <summary>How the WhatsApp AI assistant works.</summary>
public enum AssistantMode
{
    Off,
    /// <summary>Drafts each reply; a team member sends, edits or discards it.</summary>
    Suggest,
    /// <summary>Replies on its own and hands over to the team when needed.</summary>
    Auto,
}

/// <summary>
/// The agency's WhatsApp features, each switched on or off by the Owner. Switching a feature off
/// stops it straight away; nothing that was already sent or stored is removed.
/// No row = every feature at its default (see <see cref="CreateDefault"/>).
/// </summary>
public sealed class AgencyWhatsAppSettings : Entity
{
    private AgencyWhatsAppSettings() { }

    public Guid AgencyId { get; private set; }

    /// <summary>Tap-to-chat links in captions and a "Copy WhatsApp link" button.</summary>
    public bool LinksEnabled { get; private set; }
    /// <summary>The message the customer's WhatsApp opens with; {agency}, {tour} and {ref} are filled in.</summary>
    public string LinkMessageTemplate { get; private set; } = WhatsAppLink.DefaultTemplate;

    /// <summary>"Share to WhatsApp Status" on Story and Reel posts.</summary>
    public bool StatusShareEnabled { get; private set; }

    /// <summary>"WhatsApp chats" as an ad goal: the ad's button opens a chat with the agency.</summary>
    public bool ClickToChatAdsEnabled { get; private set; }
    /// <summary>The greeting customers see when a chat ad opens WhatsApp (null = a friendly default).</summary>
    public string? AdGreeting { get; private set; }

    public const int MaxGreetingLength = 300;
    public const string DefaultAdGreeting = "Hi! Thanks for your interest. Which dates are you thinking of, and how many people are travelling?";

    // ── AI assistant (needs a connected WhatsApp Business number) ────────────────

    public const int MaxKnowledgeLength = 10_000;
    public const int MaxMessageLength = 500;
    public const string DefaultHandoverMessage = "Thanks! I've passed this to our team and someone will reply shortly.";
    public const string DefaultAfterHoursMessage = "Thanks for your message! Our team is offline right now and will reply as soon as we're back.";

    /// <summary>Off, draft replies for staff (Suggest), or answer on its own (Auto).</summary>
    public AssistantMode AssistantMode { get; private set; }
    /// <summary>Turn customers' voice notes into text so the team (and the assistant) can read them.</summary>
    public bool VoiceNotesEnabled { get; private set; } = true;
    /// <summary>FAQs and policies (booking, payment, cancellation…) the assistant may quote.</summary>
    public string? KnowledgeText { get; private set; }
    public string? HandoverMessage { get; private set; }
    public string? AfterHoursMessage { get; private set; }
    /// <summary>After this many assistant replies in a row, a person takes over.</summary>
    public int MaxAiRepliesBeforeHandover { get; private set; } = 8;
    public bool NotifyByEmailOnHandover { get; private set; } = true;
    /// <summary>Days the team works, as a bit mask (bit 0 = Sunday … bit 6 = Saturday); 0 with no times = always open.</summary>
    public int OpenDays { get; private set; } = 0b0111_1111;
    /// <summary>Local opening hours (agency time zone); null = all day.</summary>
    public TimeOnly? OpensAt { get; private set; }
    public TimeOnly? ClosesAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? UpdatedByUserId { get; private set; }
    public uint Version { get; private set; }

    /// <summary>Approved templates the team can send after the 24-hour window (Meta charges per message).</summary>
    public bool FollowUpsEnabled { get; private set; }

    public void SetFollowUps(bool enabled, Guid userId, DateTimeOffset now)
    {
        FollowUpsEnabled = enabled;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }

    public string HandoverMessageOrDefault => HandoverMessage ?? DefaultHandoverMessage;
    public string AfterHoursMessageOrDefault => AfterHoursMessage ?? DefaultAfterHoursMessage;

    public void UpdateAssistant(AssistantMode mode, bool voiceNotes, string? knowledge, string? handoverMessage, string? afterHoursMessage,
        int maxAiReplies, bool notifyByEmail, int openDays, TimeOnly? opensAt, TimeOnly? closesAt, Guid userId, DateTimeOffset now)
    {
        if (!Enum.IsDefined(mode)) throw new DomainException("Choose how the assistant should work.");
        if (maxAiReplies is < 1 or > 50) throw new DomainException("Hand over after 1 to 50 assistant replies.");
        if (openDays is < 0 or > 0b0111_1111) throw new DomainException("Choose the days your team works.");
        if ((opensAt is null) != (closesAt is null)) throw new DomainException("Set both opening and closing time, or neither.");
        if (opensAt is { } o && closesAt is { } c && o == c) throw new DomainException("Opening and closing time can't be the same.");

        KnowledgeText = Clean(knowledge, MaxKnowledgeLength, "Keep the assistant's notes under 10,000 characters.");
        HandoverMessage = Clean(handoverMessage, MaxMessageLength, "Keep the handover message under 500 characters.");
        AfterHoursMessage = Clean(afterHoursMessage, MaxMessageLength, "Keep the after-hours message under 500 characters.");
        AssistantMode = mode;
        VoiceNotesEnabled = voiceNotes;
        MaxAiRepliesBeforeHandover = maxAiReplies;
        NotifyByEmailOnHandover = notifyByEmail;
        OpenDays = openDays;
        OpensAt = opensAt;
        ClosesAt = closesAt;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }

    /// <summary>Is the team at work at this local (agency time zone) moment? Overnight hours (22:00–06:00) are supported.</summary>
    public bool IsOpenAt(DateTime local)
    {
        var day = local.DayOfWeek;
        if (OpensAt is not { } opens || ClosesAt is not { } closes)
            return OpenDays == 0 || (OpenDays & (1 << (int)day)) != 0;
        var time = TimeOnly.FromDateTime(local);
        if (opens < closes)
            return (OpenDays & (1 << (int)day)) != 0 && time >= opens && time < closes;
        // Overnight: the evening part belongs to today, the early-morning part to yesterday's shift.
        if (time >= opens) return (OpenDays & (1 << (int)day)) != 0;
        var yesterday = (DayOfWeek)(((int)day + 6) % 7);
        return time < closes && (OpenDays & (1 << (int)yesterday)) != 0;
    }

    private static string? Clean(string? value, int max, string tooLong)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim();
        if (v.Length > max) throw new DomainException(tooLong);
        return v;
    }

    /// <summary>Defaults: Status sharing on (it only adds a button), caption links off until the Owner turns them on.</summary>
    public static AgencyWhatsAppSettings CreateDefault(Guid agencyId, DateTimeOffset now) => new()
    {
        AgencyId = agencyId,
        LinksEnabled = false,
        LinkMessageTemplate = WhatsAppLink.DefaultTemplate,
        StatusShareEnabled = true,
        UpdatedAt = now,
    };

    public void UpdateLinks(bool linksEnabled, string? linkMessageTemplate, bool statusShareEnabled, Guid userId, DateTimeOffset now)
    {
        var template = string.IsNullOrWhiteSpace(linkMessageTemplate) ? WhatsAppLink.DefaultTemplate : linkMessageTemplate.Trim();
        if (template.Length > WhatsAppLink.MaxTemplateLength)
            throw new DomainException($"Keep the WhatsApp message under {WhatsAppLink.MaxTemplateLength} characters.");

        LinksEnabled = linksEnabled;
        LinkMessageTemplate = template;
        StatusShareEnabled = statusShareEnabled;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }

    public void UpdateChatAds(bool enabled, string? greeting, Guid userId, DateTimeOffset now)
    {
        var clean = string.IsNullOrWhiteSpace(greeting) ? null : greeting.Trim();
        if (clean is { Length: > MaxGreetingLength })
            throw new DomainException($"Keep the greeting under {MaxGreetingLength} characters.");
        ClickToChatAdsEnabled = enabled;
        AdGreeting = clean;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }

    public string GreetingOrDefault => AdGreeting ?? DefaultAdGreeting;
}
