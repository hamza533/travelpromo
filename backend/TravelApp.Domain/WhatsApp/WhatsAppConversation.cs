using TravelApp.Domain.Common;

namespace TravelApp.Domain.WhatsApp;

public enum ConversationStatus
{
    Open,
    /// <summary>The customer is waiting for a person (new message, or the assistant handed over).</summary>
    NeedsReply,
    Closed,
}

/// <summary>How the customer found the agency.</summary>
public enum ConversationSource
{
    Direct,
    /// <summary>A chat link from a caption or a shared link (its message carried a tour code).</summary>
    Link,
    /// <summary>A WhatsApp chat ad.</summary>
    Ad,
}

public enum LeadStatus
{
    New,
    Qualified,
    Booked,
    Lost,
}

/// <summary>What the team (or the assistant) learned about the trip the customer wants.</summary>
public sealed class WhatsAppLead
{
    public string? Name { get; set; }
    public string? TravelDates { get; set; }
    public int? GroupSize { get; set; }
    public string? Budget { get; set; }
    public string? PickupCity { get; set; }
    public string? Notes { get; set; }

    public const int MaxFieldLength = 200;
    public const int MaxNotesLength = 2000;

    public WhatsAppLead Normalized() => new()
    {
        Name = Clip(Name, MaxFieldLength),
        TravelDates = Clip(TravelDates, MaxFieldLength),
        GroupSize = GroupSize is > 0 and <= 500 ? GroupSize : null,
        Budget = Clip(Budget, MaxFieldLength),
        PickupCity = Clip(PickupCity, MaxFieldLength),
        Notes = Clip(Notes, MaxNotesLength),
    };

    /// <summary>Fills in fields that are given; leaves the others as they were.</summary>
    public WhatsAppLead MergedWith(WhatsAppLead? update)
    {
        if (update is null) return this;
        var u = update.Normalized();
        return new WhatsAppLead
        {
            Name = u.Name ?? Name,
            TravelDates = u.TravelDates ?? TravelDates,
            GroupSize = u.GroupSize ?? GroupSize,
            Budget = u.Budget ?? Budget,
            PickupCity = u.PickupCity ?? PickupCity,
            Notes = u.Notes ?? Notes,
        };
    }

    private static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim();
        return v.Length > max ? v[..max] : v;
    }
}

/// <summary>
/// One customer's chat with the agency's WhatsApp number. The customer is identified by WhatsApp's
/// business-scoped user id (their phone number isn't always shared). Free-form replies are only
/// allowed within 24 hours of the customer's last message (<see cref="IsWindowOpen"/>).
/// </summary>
public sealed class WhatsAppConversation : Entity
{
    public static readonly TimeSpan ServiceWindow = TimeSpan.FromHours(24);
    public const int MaxPreviewLength = 160;

    private WhatsAppConversation() { }

    public Guid AgencyId { get; private set; }
    public Guid WhatsAppAccountId { get; private set; }
    /// <summary>WhatsApp's id for the customer (business-scoped user id; the phone number for older payloads).</summary>
    public string CustomerUserId { get; private set; } = null!;
    public List<string> PreviousCustomerUserIds { get; private set; } = [];
    /// <summary>International digits, when WhatsApp shares it.</summary>
    public string? CustomerPhone { get; private set; }
    public string? CustomerName { get; private set; }

    public DateTimeOffset? LastInboundAt { get; private set; }
    public DateTimeOffset LastMessageAt { get; private set; }
    public string? LastMessagePreview { get; private set; }
    public int UnreadCount { get; private set; }
    public ConversationStatus Status { get; private set; }
    public Guid? AssignedUserId { get; private set; }

    /// <summary>The assistant stays quiet in this chat (a person took over, or it handed over).</summary>
    public bool AiPaused { get; private set; }
    public string? AiPausedReason { get; private set; }
    public int AiRepliesSinceHuman { get; private set; }
    public DateTimeOffset? HandoverAt { get; private set; }
    public string? HandoverReason { get; private set; }

    public ConversationSource Source { get; private set; }
    public Guid? SourceTourId { get; private set; }
    public Guid? SourcePostId { get; private set; }
    public Guid? SourcePaidAdId { get; private set; }
    /// <summary>Click id from a chat ad (for ad reporting).</summary>
    public string? CtwaClid { get; private set; }

    public string? Summary { get; private set; }
    public WhatsAppLead Lead { get; private set; } = new();
    public LeadStatus LeadStatus { get; private set; }

    /// <summary>The customer agreed to receive updates (follow-up messages after the 24-hour window).</summary>
    public bool FollowUpOptIn { get; private set; }
    public DateTimeOffset? OptedOutAt { get; private set; }

    /// <summary>When the assistant should answer (a short wait collects a burst of messages); null = nothing to do.</summary>
    public DateTimeOffset? AssistantDueAt { get; private set; }
    public DateTimeOffset? AssistantClaimedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public uint Version { get; private set; }

    public bool IsOptedOut => OptedOutAt is not null;

    public static WhatsAppConversation Start(Guid agencyId, Guid accountId, string customerUserId, string? phone, string? name, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(customerUserId)) throw new DomainException("A WhatsApp customer id is required.");
        return new WhatsAppConversation
        {
            AgencyId = agencyId,
            WhatsAppAccountId = accountId,
            CustomerUserId = customerUserId.Trim(),
            CustomerPhone = Digits(phone),
            CustomerName = Clip(name, 120),
            LastMessageAt = now,
            Status = ConversationStatus.Open,
            Source = ConversationSource.Direct,
            LeadStatus = LeadStatus.New,
            CreatedAt = now,
        };
    }

    public bool IsWindowOpen(DateTimeOffset now) => LastInboundAt is { } last && now - last < ServiceWindow;

    public DateTimeOffset? WindowClosesAt => LastInboundAt?.Add(ServiceWindow);

    /// <summary>Updates what WhatsApp tells us about the customer (name, phone) without erasing what we know.</summary>
    public void UpdateCustomer(string? phone, string? name)
    {
        CustomerPhone = Digits(phone) ?? CustomerPhone;
        CustomerName = Clip(name, 120) ?? CustomerName;
    }

    /// <summary>WhatsApp gave the customer a new id (e.g. after they changed number or username).</summary>
    public void ChangeCustomerId(string newUserId)
    {
        if (string.IsNullOrWhiteSpace(newUserId) || newUserId == CustomerUserId) return;
        if (!PreviousCustomerUserIds.Contains(CustomerUserId)) PreviousCustomerUserIds = [.. PreviousCustomerUserIds, CustomerUserId];
        CustomerUserId = newUserId.Trim();
    }

    public void RecordInbound(string? preview, DateTimeOffset sentAt, DateTimeOffset now)
    {
        if (LastInboundAt is null || sentAt > LastInboundAt) LastInboundAt = sentAt;
        Touch(preview, sentAt);
        UnreadCount++;
        Status = ConversationStatus.NeedsReply;
    }

    /// <summary>A reply went out. Staff (in the inbox or on the phone app) taking part pauses the assistant.</summary>
    public void RecordOutbound(string? preview, MessageAuthor author, DateTimeOffset sentAt)
    {
        Touch(preview, sentAt);
        switch (author)
        {
            case MessageAuthor.Staff or MessageAuthor.PhoneApp:
                AiRepliesSinceHuman = 0;
                if (!AiPaused) Pause(author == MessageAuthor.Staff ? "A team member replied." : "Replied from the WhatsApp phone app.");
                if (Status == ConversationStatus.NeedsReply) Status = ConversationStatus.Open;
                AssistantDueAt = null;
                break;
            case MessageAuthor.Assistant:
                AiRepliesSinceHuman++;
                if (Status == ConversationStatus.NeedsReply) Status = ConversationStatus.Open;
                break;
        }
    }

    public void MarkRead() => UnreadCount = 0;

    public void Pause(string reason)
    {
        AiPaused = true;
        AiPausedReason = Clip(reason, 200);
        AssistantDueAt = null;
    }

    public void Resume()
    {
        AiPaused = false;
        AiPausedReason = null;
        AiRepliesSinceHuman = 0;
        HandoverAt = null;
        HandoverReason = null;
    }

    /// <summary>The assistant passes the chat to a person: it goes quiet and the chat waits for a reply.</summary>
    public void HandOver(string reason, DateTimeOffset now)
    {
        Pause(reason);
        HandoverAt = now;
        HandoverReason = Clip(reason, 200);
        Status = ConversationStatus.NeedsReply;
    }

    public void Assign(Guid? userId) => AssignedUserId = userId;

    public void SetStatus(ConversationStatus status)
    {
        if (!Enum.IsDefined(status)) throw new DomainException("Unknown conversation status.");
        Status = status;
        if (status == ConversationStatus.Closed) AssistantDueAt = null;
    }

    public void UpdateLead(WhatsAppLead? lead, LeadStatus? status)
    {
        if (lead is not null) Lead = lead.Normalized();
        if (status is { } s)
        {
            if (!Enum.IsDefined(s)) throw new DomainException("Unknown lead status.");
            LeadStatus = s;
        }
    }

    /// <summary>Adds what the assistant learned; never overwrites what staff wrote with an empty value.</summary>
    public void MergeLead(WhatsAppLead? update)
    {
        Lead = Lead.MergedWith(update);
        if (LeadStatus == LeadStatus.New && (Lead.TravelDates is not null || Lead.GroupSize is not null)) LeadStatus = LeadStatus.Qualified;
    }

    /// <summary>Where the chat came from; set once, from the first message that says so.</summary>
    public void AttributeTo(ConversationSource source, Guid? tourId, Guid? postId, Guid? paidAdId, string? ctwaClid)
    {
        if (Source != ConversationSource.Direct || source == ConversationSource.Direct) return;
        Source = source;
        SourceTourId = tourId;
        SourcePostId = postId;
        SourcePaidAdId = paidAdId;
        CtwaClid = Clip(ctwaClid, 200);
    }

    /// <summary>The tour the customer is asking about, when the chat didn't start from a link or ad that said so.</summary>
    public void SetTourOfInterest(Guid tourId) => SourceTourId ??= tourId;

    public void SetSummary(string? summary) => Summary = Clip(summary, 2000);

    public void OptOut(DateTimeOffset now)
    {
        OptedOutAt ??= now;
        FollowUpOptIn = false;
        AssistantDueAt = null;
    }

    public void OptIn()
    {
        OptedOutAt = null;
        FollowUpOptIn = true;
    }

    public void SetFollowUpOptIn(bool optIn)
    {
        if (optIn && IsOptedOut) throw new DomainException("This customer asked not to be messaged.");
        FollowUpOptIn = optIn;
    }

    // ── Assistant queue ─────────────────────────────────────────────────────────

    /// <summary>A customer message arrived: answer after a short wait, unless the assistant shouldn't.</summary>
    public void ScheduleAssistant(DateTimeOffset dueAt)
    {
        if (AiPaused || IsOptedOut || Status == ConversationStatus.Closed) return;
        AssistantDueAt = dueAt;
    }

    /// <summary>Queues storing a customer's photo or voice note, even when the assistant stays quiet here.</summary>
    public void ScheduleMediaWork(DateTimeOffset dueAt) => AssistantDueAt ??= dueAt;

    public void ClaimForAssistant(DateTimeOffset now) => AssistantClaimedAt = now;

    /// <param name="handledThrough">
    /// The customer's last message time when the work started; a newer message keeps its own due time.
    /// Null = clear regardless.
    /// </param>
    public void AssistantDone(DateTimeOffset? handledThrough = null)
    {
        if (handledThrough is null || LastInboundAt is null || LastInboundAt <= handledThrough) AssistantDueAt = null;
        AssistantClaimedAt = null;
    }

    /// <summary>Releases a claim that never finished (crash/timeout) so it can be retried.</summary>
    public void ReleaseAssistantClaim() => AssistantClaimedAt = null;

    private void Touch(string? preview, DateTimeOffset at)
    {
        if (at >= LastMessageAt || LastMessagePreview is null)
        {
            LastMessageAt = at;
            LastMessagePreview = Clip(preview, MaxPreviewLength);
        }
    }

    private static string? Digits(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string([.. phone.Where(char.IsAsciiDigit)]);
        return digits.Length is >= 6 and <= 15 ? digits : null;
    }

    private static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim();
        return v.Length > max ? v[..max] : v;
    }
}
