using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Application.Common.WhatsApp;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.Media;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Users;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp.Assistant;

/// <summary>
/// Works through one chat that has something to do: stores customer media (photos, voice notes),
/// writes voice notes out as text, then — when the assistant is on — answers, drafts a reply or
/// hands the chat to the team. Runs in its own scope; the caller has claimed the chat.
/// </summary>
public sealed class AssistantRunner(
    IApplicationDbContext db,
    IWhatsAppClient whatsApp,
    WhatsAppSending sending,
    IAiModelClient ai,
    IAiTargetResolver targets,
    IMediaStorage storage,
    StorageQuota quota,
    IEmailSender email,
    IOptions<AppLinksOptions> links,
    IOptions<WhatsAppOptions> options,
    TimeProvider time,
    ILogger<AssistantRunner> logger)
{
    private const long MaxMediaBytes = 16 * 1024 * 1024;
    private static readonly TimeSpan ModelTimeout = TimeSpan.FromSeconds(45);

    public async Task RunAsync(Guid conversationId, CancellationToken ct)
    {
        var conversation = await db.WhatsAppConversations.SingleOrDefaultAsync(c => c.Id == conversationId, ct);
        if (conversation is null) return;
        var handledThrough = conversation.LastInboundAt;
        var settings = await db.AgencyWhatsAppSettings.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == conversation.AgencyId, ct)
            ?? AgencyWhatsAppSettings.CreateDefault(conversation.AgencyId, time.GetUtcNow());
        try
        {
            await ProcessMediaAsync(conversation, settings, ct);
            await SaveAsync(ct);

            if (settings.AssistantMode != AssistantMode.Off)
                await AnswerAsync(conversation, settings, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Never leave a customer silently unanswered: the team gets the chat (and the usual email).
            logger.LogError(ex, "WhatsApp assistant failed for conversation {ConversationId}; handing over", conversation.Id);
            db.DiscardChanges();
            conversation = await db.WhatsAppConversations.SingleOrDefaultAsync(c => c.Id == conversationId, ct);
            if (conversation is null) return;
            if (settings.AssistantMode != AssistantMode.Off && !conversation.AiPaused)
                await HandOverAsync(conversation, settings, "The assistant ran into a problem with this chat.", ct, sendMessage: false);
        }
        finally
        {
            if (conversation is not null)
            {
                conversation.AssistantDone(handledThrough);
                await SaveAsync(ct);
            }
        }
    }

    /// <summary>
    /// Saves, merging with a customer message that arrived meanwhile (the webhook updates the same chat).
    /// The customer side (new message, unread count, waiting status, the next due time) is taken from
    /// the database; what the assistant did (replies, lead, summary, handover) is kept.
    /// </summary>
    private async Task SaveAsync(CancellationToken ct)
    {
        string[] customerSide =
        [
            nameof(WhatsAppConversation.LastInboundAt), nameof(WhatsAppConversation.UnreadCount), nameof(WhatsAppConversation.CustomerName),
            nameof(WhatsAppConversation.CustomerPhone), nameof(WhatsAppConversation.CustomerUserId), nameof(WhatsAppConversation.PreviousCustomerUserIds),
            nameof(WhatsAppConversation.OptedOutAt), nameof(WhatsAppConversation.Source), nameof(WhatsAppConversation.SourcePostId),
            nameof(WhatsAppConversation.SourcePaidAdId), nameof(WhatsAppConversation.CtwaClid),
        ];
        string[] newerMessageWins = [nameof(WhatsAppConversation.Status), nameof(WhatsAppConversation.LastMessageAt), nameof(WhatsAppConversation.LastMessagePreview),
            nameof(WhatsAppConversation.AssistantDueAt)];

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateConcurrencyException ex) when (attempt < 3)
            {
                foreach (var entry in ex.Entries)
                {
                    var current = await entry.GetDatabaseValuesAsync(ct);
                    if (current is null) { entry.State = EntityState.Detached; continue; }
                    if (entry.Entity is WhatsAppConversation)
                    {
                        var newerMessage = current.GetValue<DateTimeOffset?>(nameof(WhatsAppConversation.LastInboundAt))
                                           > (DateTimeOffset?)entry.Property(nameof(WhatsAppConversation.LastInboundAt)).CurrentValue;
                        foreach (var name in newerMessage ? [.. customerSide, .. newerMessageWins] : customerSide)
                        {
                            entry.Property(name).CurrentValue = current[name];
                            entry.Property(name).IsModified = false;
                        }
                        // Opting out or a person stepping in meanwhile always wins.
                        if (current.GetValue<bool>(nameof(WhatsAppConversation.AiPaused)))
                            entry.Property(nameof(WhatsAppConversation.AiPaused)).CurrentValue = true;
                    }
                    entry.OriginalValues.SetValues(current);
                }
            }
        }
    }

    // ── Media ───────────────────────────────────────────────────────────────────

    private async Task ProcessMediaAsync(WhatsAppConversation conversation, AgencyWhatsAppSettings settings, CancellationToken ct)
    {
        var pending = await db.WhatsAppMessages
            .Where(m => m.ConversationId == conversation.Id && m.Direction == MessageDirection.Inbound && m.MediaId != null && m.MediaFileId == null
                        && (m.Type == "audio" || m.Type == "image") && m.Transcript == null)
            .OrderBy(m => m.SentAt).Take(5).ToListAsync(ct);
        if (pending.Count == 0) return;

        WhatsAppSender sender;
        try
        {
            (_, sender) = await sending.SenderForAsync(conversation.WhatsAppAccountId, ct);
        }
        catch (ConflictException)
        {
            return; // disconnected: nothing to download with
        }

        foreach (var message in pending)
        {
            WhatsAppMedia media;
            try
            {
                media = await whatsApp.DownloadMediaAsync(message.MediaId!, sender.AccessToken, ct);
            }
            catch (UpstreamServiceException ex)
            {
                logger.LogWarning(ex, "Downloading WhatsApp media {MediaId} failed", message.MediaId);
                continue;
            }
            if (media.Bytes.Length > MaxMediaBytes) continue;

            await StoreAsync(conversation.AgencyId, message, media, ct);
            if (message.Type == "audio" && settings.VoiceNotesEnabled)
                message.SetTranscript(await TranscribeAsync(media, ct), time.GetUtcNow());
        }
    }

    private async Task StoreAsync(Guid agencyId, WhatsAppMessage message, WhatsAppMedia media, CancellationToken ct)
    {
        try
        {
            await quota.EnsureCanStoreAsync(agencyId, media.Bytes.Length, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return; // storage full: keep the message, skip the file (never delete anything to make room)
        }
        var extension = media.MimeType switch
        {
            var m when m.StartsWith("audio/ogg", StringComparison.OrdinalIgnoreCase) => "ogg",
            var m when m.StartsWith("audio/mpeg", StringComparison.OrdinalIgnoreCase) => "mp3",
            var m when m.StartsWith("audio/mp4", StringComparison.OrdinalIgnoreCase) || m.StartsWith("audio/aac", StringComparison.OrdinalIgnoreCase) => "m4a",
            var m when m.StartsWith("image/png", StringComparison.OrdinalIgnoreCase) => "png",
            var m when m.StartsWith("image/webp", StringComparison.OrdinalIgnoreCase) => "webp",
            var m when m.StartsWith("image/", StringComparison.OrdinalIgnoreCase) => "jpg",
            _ => "bin",
        };
        using var stream = new MemoryStream(media.Bytes);
        var stored = await storage.SaveAsync(agencyId, MediaKind.WhatsApp, stream, extension, ct);
        var file = MediaFile.Create(agencyId, MediaKind.WhatsApp, stored.RelativePath, media.MimeType.Split(';')[0].Trim(), stored.SizeBytes, null, null, time.GetUtcNow());
        db.MediaFiles.Add(file);
        message.AttachStoredMedia(file.Id, time.GetUtcNow());
    }

    /// <summary>Voice note → text with the built-in model (it understands audio; agencies' own models may not).</summary>
    private async Task<string?> TranscribeAsync(WhatsAppMedia media, CancellationToken ct)
    {
        var chain = targets.BuiltIn();
        if (chain is null) return null;
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["transcript"] = new JsonObject { ["type"] = "string" }, ["language"] = new JsonObject { ["type"] = "string" } },
            ["required"] = new JsonArray("transcript", "language"),
        };
        var prompt = new AiPrompt(
            "You write out WhatsApp voice notes for a travel agency. Keep the speaker's language: Urdu in Urdu script, English in English, mixed speech as spoken. Don't translate or summarise.",
            "Write out this voice note word for word.",
            [new AiImage(media.MimeType.Split(';')[0].Trim(), Convert.ToBase64String(media.Bytes))],
            schema, 0.0, 2048);
        try
        {
            var (json, _) = await AiCalls.GenerateWithFallbackAsync(ai, chain, prompt, ModelTimeout, ct);
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("transcript", out var t) ? t.GetString() : null;
        }
        catch (Exception ex) when (ex is AiProviderException or JsonException)
        {
            logger.LogWarning(ex, "Transcribing a voice note failed");
            return null;
        }
    }

    // ── Answering ───────────────────────────────────────────────────────────────

    private async Task AnswerAsync(WhatsAppConversation conversation, AgencyWhatsAppSettings settings, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (conversation.AiPaused || conversation.IsOptedOut || conversation.Status == ConversationStatus.Closed || !conversation.IsWindowOpen(now)) return;

        var history = await db.WhatsAppMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversation.Id && m.Status != MessageStatus.Discarded && m.Status != MessageStatus.Suggested && m.Status != MessageStatus.Failed)
            .OrderByDescending(m => m.SentAt).Take(AssistantPrompt.MaxHistory).ToListAsync(ct);
        history.Reverse();
        var last = history.LastOrDefault();
        // Only answer when the customer spoke last.
        if (last is null || last.Direction != MessageDirection.Inbound) return;
        // A voice note we couldn't write out: the team has to listen.
        if (last.Type == "audio" && last.Transcript is null)
        {
            await HandOverAsync(conversation, settings, settings.VoiceNotesEnabled ? "A voice note couldn't be written out." : "The customer sent a voice note.", ct, sendMessage: settings.AssistantMode == AssistantMode.Auto);
            return;
        }
        // Old drafts are replaced by the new one.
        var staleDrafts = await db.WhatsAppMessages.Where(m => m.ConversationId == conversation.Id && m.Status == MessageStatus.Suggested).ToListAsync(ct);
        foreach (var draft in staleDrafts) draft.Discard(now);

        var agencyCap = await db.WhatsAppMessages.CountAsync(m => m.AgencyId == conversation.AgencyId && m.Author == MessageAuthor.Assistant
                                                                && m.CreatedAt >= now.AddDays(-1), ct);
        if (agencyCap >= AssistantGuards.DailyReplyCap)
        {
            await HandOverAsync(conversation, settings, "The assistant reached today's reply limit.", ct, sendMessage: false);
            return;
        }
        if (conversation.AiRepliesSinceHuman >= settings.MaxAiRepliesBeforeHandover)
        {
            await HandOverAsync(conversation, settings, "The assistant answered several messages in a row; a person should follow up.", ct, settings.AssistantMode == AssistantMode.Auto);
            return;
        }

        var lastCustomerText = string.Join("\n", history.Where(m => m.Direction == MessageDirection.Inbound).TakeLast(3).Select(m => m.Text ?? m.Transcript));
        if (AssistantGuards.HandoverTrigger(lastCustomerText) is { } trigger)
        {
            await HandOverAsync(conversation, settings, trigger, ct, settings.AssistantMode == AssistantMode.Auto);
            return;
        }

        var context = await BuildContextAsync(conversation, settings, history, ct);
        var chain = await targets.ResolveAsync(conversation.AgencyId, AiTask.Chat, ct);
        if (chain is null)
        {
            await HandOverAsync(conversation, settings, "The assistant isn't available right now.", ct, sendMessage: false);
            return;
        }

        // Blue ticks and "typing…" while the reply is written (Auto mode only: in Suggest mode a person still has to read it).
        if (settings.AssistantMode == AssistantMode.Auto && last.Wamid is { } wamid)
        {
            try
            {
                var (_, sender) = await sending.SenderForAsync(conversation.WhatsAppAccountId, ct);
                await whatsApp.MarkReadAsync(sender, wamid, showTyping: true, ct);
            }
            catch (Exception ex) when (ex is UpstreamServiceException or ConflictException)
            {
                // Only a nicety; sending the reply reports a broken connection properly.
                logger.LogDebug(ex, "Typing indicator failed");
            }
        }

        AssistantReply? reply;
        string model;
        try
        {
            var prompt = new AiPrompt(AssistantPrompt.System(context), AssistantPrompt.User(context), [], AssistantPrompt.Schema(), 0.3, 2048);
            var (json, used) = await AiCalls.GenerateWithFallbackAsync(ai, chain, prompt, ModelTimeout, ct);
            reply = AssistantReply.Parse(json);
            model = chain.IsBuiltIn ? $"built-in:{used.Model}" : $"own:{used.Model}";
        }
        catch (AiProviderException ex)
        {
            logger.LogWarning(ex, "Assistant reply failed for conversation {ConversationId}", conversation.Id);
            await HandOverAsync(conversation, settings, "The assistant couldn't answer just now.", ct, settings.AssistantMode == AssistantMode.Auto);
            return;
        }
        if (reply is null || string.IsNullOrWhiteSpace(reply.Reply))
        {
            await HandOverAsync(conversation, settings, "The assistant couldn't answer just now.", ct, settings.AssistantMode == AssistantMode.Auto);
            return;
        }

        // What it learned is kept whatever happens next.
        conversation.MergeLead(reply.LeadUpdate());
        if (!string.IsNullOrWhiteSpace(reply.Summary)) conversation.SetSummary(reply.Summary);
        if (reply.OptIn && !conversation.IsOptedOut) conversation.SetFollowUpOptIn(true);
        if (Guid.TryParse(reply.TourId, out var tourId) && context.Tours.Any(t => t.Id == tourId))
            conversation.SetTourOfInterest(tourId);

        var unverified = AssistantGuards.UnverifiedAmounts(reply.Reply, AssistantPrompt.Facts(context));
        var needsPerson = reply.Handover || AssistantGuards.IntentNeedsPerson(reply.Intent) || reply.Confidence < AssistantGuards.MinConfidence;
        var reason = !string.IsNullOrWhiteSpace(reply.HandoverReason) ? reply.HandoverReason
            : AssistantGuards.IntentNeedsPerson(reply.Intent) ? $"The customer wants to {(reply.Intent == "booking" ? "book" : reply.Intent == "payment" ? "pay" : "talk to a person")}."
            : reply.Confidence < AssistantGuards.MinConfidence ? "The assistant wasn't sure of the answer."
            : null;
        var meta = JsonSerializer.Serialize(new { reply.Intent, reply.Confidence, reply.Language, model, unverified });

        // Re-check just before acting: the customer may have written again, or a person stepped in.
        if (await ChangedMeanwhileAsync(conversation, last, ct)) return;

        var image = reply.AttachTourImage && context.FocusTour is { } focus ? await TourImageAsync(conversation.AgencyId, focus.Id, ct) : null;
        var now2 = time.GetUtcNow();
        if (settings.AssistantMode == AssistantMode.Suggest || unverified.Count > 0)
        {
            db.WhatsAppMessages.Add(WhatsAppMessage.Suggestion(conversation.AgencyId, conversation.Id, reply.Reply, meta, now2));
            if (unverified.Count > 0) await HandOverAsync(conversation, settings, $"Check the amounts in the suggested reply ({string.Join(", ", unverified)}).", ct, sendMessage: false);
            else if (needsPerson) await HandOverAsync(conversation, settings, reason ?? "A person should take over.", ct, sendMessage: false);
            else if (!context.TeamOnline) await SendAfterHoursOnceAsync(conversation, settings, ct);
            return;
        }

        // Auto mode.
        var message = WhatsAppMessage.Outgoing(conversation.AgencyId, conversation.Id, MessageAuthor.Assistant, null, reply.Reply, now2, meta);
        db.WhatsAppMessages.Add(message);
        await sending.SendAsync(conversation, message, ct, image);
        if (needsPerson) await HandOverAsync(conversation, settings, reason ?? "A person should take over.", ct, sendMessage: false);
    }

    private async Task<AssistantContext> BuildContextAsync(WhatsAppConversation c, AgencyWhatsAppSettings settings, List<WhatsAppMessage> history, CancellationToken ct)
    {
        var agency = await db.Agencies.AsNoTracking().SingleAsync(a => a.Id == c.AgencyId, ct);
        var tours = await db.Tours.AsNoTracking().Where(t => t.AgencyId == c.AgencyId)
            .OrderByDescending(t => t.UpdatedAt).Take(AssistantPrompt.MaxCatalog).ToListAsync(ct);
        var focus = c.SourceTourId is { } id ? tours.FirstOrDefault(t => t.Id == id) ?? await db.Tours.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct) : null;
        // A tour code typed later in the chat also counts.
        if (focus is null)
        {
            var code = history.Select(m => WhatsAppLink.FindRefCode(m.Text)).LastOrDefault(x => x is not null);
            if (code is not null) focus = tours.FirstOrDefault(t => t.RefCode == code);
        }
        if (focus is null && tours.Count == 1) focus = tours[0];

        var localNow = AgencyClock(agency.Preferences.TimeZone);
        var source = c.Source switch
        {
            ConversationSource.Ad => focus is null ? "The customer came from one of the agency's ads." : $"The customer came from an ad for {focus.Title}.",
            ConversationSource.Link => focus is null ? null : $"The customer tapped a chat link for {focus.Title}.",
            _ => null,
        };
        return new AssistantContext(
            agency.Name, agency.City, agency.WhatsAppNumber ?? agency.ContactPhone, agency.Website,
            agency.Preferences.UseEmojis, agency.Preferences.ToneOfVoice.ToString(), settings.KnowledgeText,
            settings.IsOpenAt(localNow), tours, focus, source, c.Lead, c.Summary, history);
    }

    private DateTime AgencyClock(string timeZone)
    {
        try
        {
            return TimeZoneInfo.ConvertTime(time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(timeZone)).DateTime;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return time.GetUtcNow().UtcDateTime;
        }
    }

    private async Task<bool> ChangedMeanwhileAsync(WhatsAppConversation conversation, WhatsAppMessage last, CancellationToken ct)
    {
        var newer = await db.WhatsAppMessages.AsNoTracking().AnyAsync(m => m.ConversationId == conversation.Id && m.Id != last.Id && m.SentAt > last.SentAt, ct);
        var paused = await db.WhatsAppConversations.AsNoTracking().Where(c => c.Id == conversation.Id).Select(c => c.AiPaused || c.OptedOutAt != null).SingleAsync(ct);
        if (paused) return true;
        if (!newer) return false;
        // The customer wrote again: answer everything together a moment later.
        conversation.AssistantDone();
        conversation.ScheduleAssistant(time.GetUtcNow().AddSeconds(options.Value.AssistantDebounceSeconds));
        await SaveAsync(ct);
        return true;
    }

    /// <summary>The newest picture made for this tour (an image post, story or carousel cover), as a public address.</summary>
    private async Task<string?> TourImageAsync(Guid agencyId, Guid tourId, CancellationToken ct)
    {
        var post = await (from p in db.Posts.AsNoTracking()
                          join c in db.Campaigns.AsNoTracking() on p.CampaignId equals c.Id
                          where p.AgencyId == agencyId && c.TourId == tourId && p.Status != PostStatus.Draft
                                && (p.Format == PostFormat.ImagePost || p.Format == PostFormat.Story || p.Format == PostFormat.Carousel)
                          orderby p.UpdatedAt descending
                          select p).FirstOrDefaultAsync(ct);
        var asset = post?.Assets.Where(a => a.Role == PostAssetRole.Image).OrderBy(a => a.Order).FirstOrDefault();
        if (asset is null) return null;
        if (asset.MediaFileId is { } fileId)
        {
            var path = await db.MediaFiles.AsNoTracking().Where(f => f.Id == fileId).Select(f => f.RelativePath).SingleOrDefaultAsync(ct);
            return path is null ? null : storage.GetPublicUrl(path);
        }
        return asset.ExternalUrl;
    }

    // ── Handover ────────────────────────────────────────────────────────────────

    private async Task HandOverAsync(WhatsAppConversation conversation, AgencyWhatsAppSettings settings, string reason, CancellationToken ct, bool sendMessage)
    {
        var wasPaused = conversation.AiPaused;
        if (sendMessage && !conversation.IsOptedOut && conversation.IsWindowOpen(time.GetUtcNow()))
        {
            var agencyZone = await db.Agencies.AsNoTracking().Where(a => a.Id == conversation.AgencyId).Select(a => a.Preferences.TimeZone).SingleAsync(ct);
            var text = settings.IsOpenAt(AgencyClock(agencyZone)) ? settings.HandoverMessageOrDefault : settings.AfterHoursMessageOrDefault;
            var message = WhatsAppMessage.Outgoing(conversation.AgencyId, conversation.Id, MessageAuthor.Assistant, null, text, time.GetUtcNow(),
                JsonSerializer.Serialize(new { intent = "handover", reason }));
            db.WhatsAppMessages.Add(message);
            await sending.SendAsync(conversation, message, ct);
        }
        conversation.HandOver(reason, time.GetUtcNow());
        await SaveAsync(ct);
        if (!wasPaused && settings.NotifyByEmailOnHandover) await NotifyAsync(conversation, reason, ct);
    }

    /// <summary>Suggest mode after hours: tell the customer once that the team will reply later.</summary>
    private async Task SendAfterHoursOnceAsync(WhatsAppConversation conversation, AgencyWhatsAppSettings settings, CancellationToken ct)
    {
        var since = time.GetUtcNow().AddHours(-12);
        var recentlyTold = await db.WhatsAppMessages.AnyAsync(m => m.ConversationId == conversation.Id && m.Direction == MessageDirection.Outbound
                                                                && m.Status != MessageStatus.Suggested && m.Status != MessageStatus.Discarded && m.SentAt >= since, ct);
        if (recentlyTold) return;
        var message = WhatsAppMessage.Outgoing(conversation.AgencyId, conversation.Id, MessageAuthor.Assistant, null, settings.AfterHoursMessageOrDefault,
            time.GetUtcNow(), JsonSerializer.Serialize(new { intent = "after-hours" }));
        db.WhatsAppMessages.Add(message);
        await sending.SendAsync(conversation, message, ct);
    }

    private async Task NotifyAsync(WhatsAppConversation conversation, string reason, CancellationToken ct)
    {
        var recipients = await db.AgencyUsers.AsNoTracking()
            .Where(u => u.AgencyId == conversation.AgencyId && u.RemovedAt == null
                        && (conversation.AssignedUserId != null ? u.Id == conversation.AssignedUserId : u.Role == TeamRole.Owner))
            .Select(u => u.Email).ToListAsync(ct);
        var who = conversation.CustomerName ?? (conversation.CustomerPhone is { } p ? $"+{p}" : "A customer");
        var url = links.Value.Frontend("/inbox");
        var subject = $"WhatsApp: {who} needs a reply";
        var text = $"{who} needs a reply on WhatsApp.\n\nWhy: {reason}\n\nOpen the inbox: {url}";
        var html = $"<p><strong>{System.Net.WebUtility.HtmlEncode(who)}</strong> needs a reply on WhatsApp.</p><p>Why: {System.Net.WebUtility.HtmlEncode(reason)}</p><p><a href=\"{url}\">Open the inbox</a></p>";
        foreach (var to in recipients)
        {
            try { await email.SendAsync(to, subject, html, text, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogWarning(ex, "Handover email to a team member failed"); }
        }
    }
}
