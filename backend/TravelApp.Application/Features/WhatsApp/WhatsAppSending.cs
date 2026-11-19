using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp;

/// <summary>Sends replies through the agency's connected WhatsApp number and records the outcome on the message.</summary>
public sealed class WhatsAppSending(IApplicationDbContext db, IWhatsAppClient client, ITokenProtector protector, TimeProvider time, ILogger<WhatsAppSending> logger)
{
    /// <summary>The connected number and its decrypted access, or a plain-words error.</summary>
    public async Task<(WhatsAppAccount Account, WhatsAppSender Sender)> SenderForAsync(Guid accountId, CancellationToken ct)
    {
        var account = await db.WhatsAppAccounts.SingleOrDefaultAsync(a => a.Id == accountId, ct);
        if (account is null || !account.IsConnected)
            throw new ConflictException("Your WhatsApp number is disconnected. Connect it again in Settings → WhatsApp.");
        try
        {
            return (account, new WhatsAppSender(account.PhoneNumberId, protector.Unprotect(account.ProtectedAccessToken)));
        }
        catch (Exception ex) when (ex is not ConflictException)
        {
            logger.LogWarning(ex, "WhatsApp access for account {AccountId} can't be decrypted", accountId);
            throw new ConflictException("Your WhatsApp connection needs to be set up again in Settings → WhatsApp.");
        }
    }

    public static WhatsAppRecipient RecipientOf(WhatsAppConversation conversation) => new(conversation.CustomerPhone, conversation.CustomerUserId);

    /// <summary>
    /// Sends a pending text message (and, optionally, a picture first). The message ends as Sent or
    /// Failed; the conversation records the reply. Doesn't save: the caller does.
    /// </summary>
    public async Task<bool> SendAsync(WhatsAppConversation conversation, WhatsAppMessage message, CancellationToken ct, string? imageUrl = null)
    {
        var now = time.GetUtcNow();
        if (conversation.IsOptedOut)
        {
            message.MarkFailed("This customer asked not to be messaged.", now);
            return false;
        }
        if (!conversation.IsWindowOpen(now))
        {
            message.MarkFailed("More than 24 hours have passed since the customer's last message, so WhatsApp only allows an approved follow-up.", now);
            return false;
        }

        try
        {
            var (_, sender) = await SenderForAsync(conversation.WhatsAppAccountId, ct);
            var to = RecipientOf(conversation);
            if (imageUrl is not null) await client.SendImageAsync(sender, to, imageUrl, null, ct);
            var wamid = await client.SendTextAsync(sender, to, message.Text!, ct);
            message.MarkSent(wamid, time.GetUtcNow());
            conversation.RecordOutbound(message.Preview, message.Author, time.GetUtcNow());
            return true;
        }
        catch (Exception ex) when (ex is UpstreamServiceException or ConflictException)
        {
            logger.LogWarning(ex, "WhatsApp reply in conversation {ConversationId} failed", conversation.Id);
            message.MarkFailed(ex.Message, time.GetUtcNow());
            return false;
        }
    }
}
