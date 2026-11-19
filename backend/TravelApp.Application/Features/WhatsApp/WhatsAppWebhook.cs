using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp;

/// <summary>
/// Stores what WhatsApp sent to our callback address: customer messages, delivery updates,
/// phone-app replies and id changes. Idempotent (Meta re-delivers): a message id is stored once.
/// </summary>
public sealed record IngestWhatsAppWebhookCommand(JsonElement Payload) : IRequest<int>;

internal sealed class IngestWhatsAppWebhookHandler(
    IApplicationDbContext db,
    TimeProvider time,
    IEnumerable<IWhatsAppEventObserver> observers,
    Microsoft.Extensions.Options.IOptions<TravelApp.Application.Common.WhatsApp.WhatsAppOptions> options,
    ILogger<IngestWhatsAppWebhookHandler> logger) : IRequestHandler<IngestWhatsAppWebhookCommand, int>
{
    public async Task<int> Handle(IngestWhatsAppWebhookCommand request, CancellationToken cancellationToken)
    {
        var events = WhatsAppWebhookParser.Parse(request.Payload);
        if (events.Count == 0) return 0;

        var phoneIds = events.Select(e => e.PhoneNumberId).Where(id => id.Length > 0).Distinct().ToList();
        var accounts = await db.WhatsAppAccounts
            .Where(a => phoneIds.Contains(a.PhoneNumberId) && a.Status == WhatsAppAccountStatus.Connected)
            .ToDictionaryAsync(a => a.PhoneNumberId, cancellationToken);

        var now = time.GetUtcNow();
        var stored = 0;
        var touched = new HashSet<Guid>();
        foreach (var e in events)
        {
            if (e is AccountRemovedEvent removed)
            {
                var gone = await db.WhatsAppAccounts.Where(a => a.WabaId == removed.WabaId && a.Status == WhatsAppAccountStatus.Connected).ToListAsync(cancellationToken);
                foreach (var a in gone)
                {
                    a.Disconnect(now);
                    a.RecordError("The WhatsApp Business account removed this app. Connect it again in Settings → WhatsApp.");
                }
                continue;
            }
            if (e is TemplateStatusEvent template)
            {
                foreach (var observer in observers) await observer.OnTemplateStatusAsync(template, cancellationToken);
                continue;
            }
            if (!accounts.TryGetValue(e.PhoneNumberId, out var account))
            {
                logger.LogInformation("WhatsApp event for unknown or disconnected number {PhoneNumberId} ignored", e.PhoneNumberId);
                continue;
            }

            switch (e)
            {
                case InboundMessageEvent m:
                    if (await StoreInboundAsync(account, m, now, cancellationToken) is { } conversationId)
                    {
                        stored++;
                        touched.Add(conversationId);
                    }
                    break;
                case EchoEvent echo:
                    if (await StoreEchoAsync(account, echo, now, cancellationToken)) stored++;
                    break;
                case StatusEvent s:
                    var message = await db.WhatsAppMessages.SingleOrDefaultAsync(x => x.Wamid == s.Wamid && x.AgencyId == account.AgencyId, cancellationToken);
                    message?.ApplyDeliveryStatus(s.Status, s.Billable, s.Category, s.Error, now);
                    break;
                case UserIdChangedEvent change:
                    var conversation = await db.WhatsAppConversations.SingleOrDefaultAsync(
                        c => c.WhatsAppAccountId == account.Id && c.CustomerUserId == change.PreviousUserId, cancellationToken);
                    conversation?.ChangeCustomerId(change.NewUserId);
                    break;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var id in touched)
            foreach (var observer in observers) await observer.OnCustomerMessageAsync(id, cancellationToken);
        return stored;
    }

    private async Task<WhatsAppConversation> ConversationForAsync(WhatsAppAccount account, string userId, string? phone, string? name,
        DateTimeOffset now, CancellationToken ct)
    {
        var conversation = db.WhatsAppConversations.Local.FirstOrDefault(c => c.WhatsAppAccountId == account.Id && c.CustomerUserId == userId)
            ?? await db.WhatsAppConversations.SingleOrDefaultAsync(c => c.WhatsAppAccountId == account.Id && c.CustomerUserId == userId, ct);
        // Older chats may be keyed by phone number (before WhatsApp's user ids) or by an earlier id.
        if (conversation is null && phone is not null)
        {
            conversation = await db.WhatsAppConversations.FirstOrDefaultAsync(
                c => c.WhatsAppAccountId == account.Id && (c.CustomerPhone == phone || c.CustomerUserId == phone), ct);
            conversation?.ChangeCustomerId(userId);
        }
        conversation ??= await db.WhatsAppConversations.FirstOrDefaultAsync(
            c => c.WhatsAppAccountId == account.Id && c.PreviousCustomerUserIds.Contains(userId), ct);

        if (conversation is null)
        {
            conversation = WhatsAppConversation.Start(account.AgencyId, account.Id, userId, phone, name, now);
            db.WhatsAppConversations.Add(conversation);
        }
        else
        {
            conversation.UpdateCustomer(phone, name);
        }
        return conversation;
    }

    private async Task<Guid?> StoreInboundAsync(WhatsAppAccount account, InboundMessageEvent m, DateTimeOffset now, CancellationToken ct)
    {
        if (await db.WhatsAppMessages.AnyAsync(x => x.Wamid == m.Wamid, ct)) return null;

        var conversation = await ConversationForAsync(account, m.UserId, m.Phone, m.ProfileName, now, ct);
        var message = WhatsAppMessage.Inbound(account.AgencyId, conversation.Id, m.Wamid, m.Type, m.Text, m.MediaId, m.MediaMime, m.ReferralJson, m.SentAt, now);
        db.WhatsAppMessages.Add(message);
        conversation.RecordInbound(message.Preview, m.SentAt, now);
        await AttributeAsync(account.AgencyId, conversation, m, ct);

        switch (WhatsAppKeywords.Classify(m.Text))
        {
            case WhatsAppKeyword.OptOut:
                conversation.OptOut(now);
                break;
            case WhatsAppKeyword.OptIn:
                conversation.OptIn();
                break;
        }

        // After a short wait (a burst of messages gets one answer): store photos/voice notes, and answer
        // when the assistant is on. The worker re-checks everything before it acts.
        var settings = await SettingsForAsync(account.AgencyId, ct);
        if (settings.AssistantMode != AssistantMode.Off || m.MediaId is not null)
        {
            // Only the due time moves; a claim held by a running assistant is left alone, so the same chat
            // is never worked on twice at once (the runner picks up the new message when it finishes).
            if (!conversation.IsOptedOut) conversation.ScheduleAssistant(now.AddSeconds(options.Value.AssistantDebounceSeconds));
            // Media still needs storing even when the assistant stays quiet in this chat.
            if (conversation.AssistantDueAt is null && m.MediaId is not null && !conversation.IsOptedOut) conversation.ScheduleMediaWork(now.AddSeconds(2));
        }
        return conversation.Id;
    }

    private readonly Dictionary<Guid, AgencyWhatsAppSettings> _settings = [];

    private async Task<AgencyWhatsAppSettings> SettingsForAsync(Guid agencyId, CancellationToken ct)
    {
        if (_settings.TryGetValue(agencyId, out var cached)) return cached;
        var settings = await db.AgencyWhatsAppSettings.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == agencyId, ct)
                       ?? AgencyWhatsAppSettings.CreateDefault(agencyId, time.GetUtcNow());
        _settings[agencyId] = settings;
        return settings;
    }

    private async Task<bool> StoreEchoAsync(WhatsAppAccount account, EchoEvent echo, DateTimeOffset now, CancellationToken ct)
    {
        if (await db.WhatsAppMessages.AnyAsync(x => x.Wamid == echo.Wamid, ct)) return false;
        var conversation = await ConversationForAsync(account, echo.UserId, echo.Phone, null, now, ct);
        var message = WhatsAppMessage.PhoneAppEcho(account.AgencyId, conversation.Id, echo.Wamid, echo.Type, echo.Text, echo.SentAt, now);
        db.WhatsAppMessages.Add(message);
        conversation.RecordOutbound(message.Preview, MessageAuthor.PhoneApp, echo.SentAt);
        return true;
    }

    /// <summary>
    /// Where the chat came from: a WhatsApp chat ad (the message names the ad) or a chat link (the
    /// pre-filled text carries a tour code). Only the first message that tells us counts.
    /// </summary>
    private async Task AttributeAsync(Guid agencyId, WhatsAppConversation conversation, InboundMessageEvent m, CancellationToken ct)
    {
        if (conversation.Source != ConversationSource.Direct) return;

        if (m.ReferralSourceType == "ad" && m.ReferralSourceId is { } adId)
        {
            var ad = await db.PaidAds.AsNoTracking().Where(a => a.AgencyId == agencyId && a.MetaAdId == adId)
                .Select(a => new { a.Id, a.PostId }).FirstOrDefaultAsync(ct);
            Guid? tourId = null;
            if (ad is not null)
            {
                tourId = await (from p in db.Posts.AsNoTracking()
                                join c in db.Campaigns.AsNoTracking() on p.CampaignId equals c.Id
                                where p.Id == ad.PostId
                                select c.TourId).FirstOrDefaultAsync(ct);
            }
            conversation.AttributeTo(ConversationSource.Ad, tourId, ad?.PostId, ad?.Id, m.CtwaClid);
            return;
        }

        if (WhatsAppLink.FindRefCode(m.Text) is { } code)
        {
            var tourId = await db.Tours.AsNoTracking().Where(t => t.AgencyId == agencyId && t.RefCode == code)
                .Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct);
            if (tourId is not null) conversation.AttributeTo(ConversationSource.Link, tourId, null, null, null);
        }
    }
}

/// <summary>Things that react to incoming WhatsApp traffic (the assistant, follow-up templates).</summary>
public interface IWhatsAppEventObserver
{
    /// <summary>A customer wrote in this conversation (after it was saved).</summary>
    Task OnCustomerMessageAsync(Guid conversationId, CancellationToken ct) => Task.CompletedTask;

    /// <summary>Meta approved/rejected a template.</summary>
    Task OnTemplateStatusAsync(TemplateStatusEvent e, CancellationToken ct) => Task.CompletedTask;
}

public enum WhatsAppKeyword
{
    None,
    OptOut,
    OptIn,
}

/// <summary>Messages that change whether we may write to the customer (English, Urdu, Roman Urdu).</summary>
public static class WhatsAppKeywords
{
    private static readonly HashSet<string> Stop = new(StringComparer.OrdinalIgnoreCase)
    {
        "stop", "unsubscribe", "stop messages", "band karo", "band karein", "band kro", "mat bhejo", "بند کرو", "بند کریں", "مت بھیجو", "مت بھیجیں",
    };

    private static readonly HashSet<string> Start = new(StringComparer.OrdinalIgnoreCase) { "start", "subscribe", "shuru karo", "شروع کرو" };

    public static WhatsAppKeyword Classify(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return WhatsAppKeyword.None;
        var t = text.Trim().TrimEnd('.', '!', '۔').Trim();
        if (Stop.Contains(t)) return WhatsAppKeyword.OptOut;
        if (Start.Contains(t)) return WhatsAppKeyword.OptIn;
        return WhatsAppKeyword.None;
    }
}
