using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp;

public sealed record ConversationSummaryDto(
    Guid Id,
    string DisplayName,
    string? Phone,
    string? LastMessagePreview,
    DateTimeOffset LastMessageAt,
    int UnreadCount,
    ConversationStatus Status,
    LeadStatus LeadStatus,
    ConversationSource Source,
    string? TourTitle,
    bool AiPaused,
    bool WindowOpen,
    DateTimeOffset? WindowClosesAt,
    Guid? AssignedUserId,
    string? AssignedName,
    bool OptedOut,
    bool HasSuggestion);

public sealed record WhatsAppMessageDto(
    Guid Id,
    MessageDirection Direction,
    MessageAuthor Author,
    string? AuthorName,
    string Type,
    string? Text,
    string? Transcript,
    string? MediaUrl,
    MessageStatus Status,
    string? Error,
    DateTimeOffset SentAt);

public sealed record ConversationDetailDto(
    ConversationSummaryDto Conversation,
    WhatsAppLead Lead,
    string? Summary,
    string? AiPausedReason,
    string? HandoverReason,
    Guid? SourceTourId,
    Guid? SourcePostId,
    bool FollowUpOptIn,
    IReadOnlyList<WhatsAppMessageDto> Messages);

public sealed record WhatsAppInboxSummaryDto(bool Connected, int Unread, int NeedsReply);

internal static class InboxQueries
{
    public const int MaxMessages = 300;

    public static async Task<List<ConversationSummaryDto>> SummariesAsync(IApplicationDbContext db, IQueryable<WhatsAppConversation> query, DateTimeOffset now, CancellationToken ct)
    {
        var rows = await query.ToListAsync(ct);
        var tourIds = rows.Where(r => r.SourceTourId is not null).Select(r => r.SourceTourId!.Value).Distinct().ToList();
        var tours = await db.Tours.AsNoTracking().Where(t => tourIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Title, ct);
        var userIds = rows.Where(r => r.AssignedUserId is not null).Select(r => r.AssignedUserId!.Value).Distinct().ToList();
        var users = await db.AgencyUsers.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var ids = rows.Select(r => r.Id).ToList();
        var withSuggestion = await db.WhatsAppMessages.AsNoTracking()
            .Where(m => ids.Contains(m.ConversationId) && m.Status == MessageStatus.Suggested)
            .Select(m => m.ConversationId).Distinct().ToListAsync(ct);

        return [.. rows.Select(c => new ConversationSummaryDto(
            c.Id,
            c.CustomerName ?? (c.CustomerPhone is { } p ? $"+{p}" : "WhatsApp customer"),
            c.CustomerPhone is { } phone ? $"+{phone}" : null,
            c.LastMessagePreview,
            c.LastMessageAt,
            c.UnreadCount,
            c.Status,
            c.LeadStatus,
            c.Source,
            c.SourceTourId is { } t ? tours.GetValueOrDefault(t) : null,
            c.AiPaused,
            c.IsWindowOpen(now),
            c.WindowClosesAt,
            c.AssignedUserId,
            c.AssignedUserId is { } u ? users.GetValueOrDefault(u) : null,
            c.IsOptedOut,
            withSuggestion.Contains(c.Id)))];
    }

    public static async Task<ConversationDetailDto> DetailAsync(IApplicationDbContext db, IMediaStorage storage, WhatsAppConversation c, DateTimeOffset now, CancellationToken ct)
    {
        var summary = (await SummariesAsync(db, db.WhatsAppConversations.AsNoTracking().Where(x => x.Id == c.Id), now, ct)).Single();
        var messages = await db.WhatsAppMessages.AsNoTracking()
            .Where(m => m.ConversationId == c.Id && m.Status != MessageStatus.Discarded)
            .OrderByDescending(m => m.SentAt).ThenByDescending(m => m.CreatedAt).Take(MaxMessages)
            .ToListAsync(ct);
        messages.Reverse();
        var authorIds = messages.Where(m => m.AuthorUserId is not null).Select(m => m.AuthorUserId!.Value).Distinct().ToList();
        var authors = await db.AgencyUsers.AsNoTracking().Where(u => authorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        return new ConversationDetailDto(summary, c.Lead, c.Summary, c.AiPausedReason, c.HandoverReason, c.SourceTourId, c.SourcePostId, c.FollowUpOptIn,
            [.. messages.Select(m => new WhatsAppMessageDto(
                m.Id, m.Direction, m.Author,
                m.AuthorUserId is { } a ? authors.GetValueOrDefault(a) : null,
                m.Type, m.Text, m.Transcript,
                // Served through the signed-in route (customer media is never public); the app prefixes its API address.
                m.MediaFileId is not null ? $"/whatsapp/media/{m.Id}" : null,
                m.Status, m.ErrorMessage, m.SentAt))]);
    }

    public static async Task<WhatsAppConversation> LoadAsync(IApplicationDbContext db, Guid agencyId, Guid id, CancellationToken ct) =>
        await db.WhatsAppConversations.SingleOrDefaultAsync(c => c.Id == id && c.AgencyId == agencyId, ct)
        ?? throw new NotFoundException(nameof(WhatsAppConversation), id);
}

// ── Queries ───────────────────────────────────────────────────────────────────

public enum InboxFilter
{
    All,
    NeedsReply,
    Mine,
    Unread,
    Closed,
}

public sealed record ListConversationsQuery(InboxFilter Filter = InboxFilter.All, string? Search = null) : IRequest<IReadOnlyList<ConversationSummaryDto>>;

internal sealed class ListConversationsHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ListConversationsQuery, IReadOnlyList<ConversationSummaryDto>>
{
    public async Task<IReadOnlyList<ConversationSummaryDto>> Handle(ListConversationsQuery request, CancellationToken cancellationToken)
    {
        var query = db.WhatsAppConversations.AsNoTracking().Where(c => c.AgencyId == currentUser.AgencyId);
        query = request.Filter switch
        {
            InboxFilter.NeedsReply => query.Where(c => c.Status == ConversationStatus.NeedsReply),
            InboxFilter.Mine => query.Where(c => c.AssignedUserId == currentUser.UserId && c.Status != ConversationStatus.Closed),
            InboxFilter.Unread => query.Where(c => c.UnreadCount > 0),
            InboxFilter.Closed => query.Where(c => c.Status == ConversationStatus.Closed),
            _ => query.Where(c => c.Status != ConversationStatus.Closed),
        };
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            var digits = new string([.. term.Where(char.IsAsciiDigit)]);
            query = query.Where(c => (c.CustomerName != null && c.CustomerName.ToLower().Contains(term))
                                     || (digits.Length >= 3 && c.CustomerPhone != null && c.CustomerPhone.Contains(digits))
                                     || (c.LastMessagePreview != null && c.LastMessagePreview.ToLower().Contains(term)));
        }
        return await InboxQueries.SummariesAsync(db, query.OrderByDescending(c => c.LastMessageAt).Take(200), time.GetUtcNow(), cancellationToken);
    }
}

public sealed record GetConversationQuery(Guid ConversationId) : IRequest<ConversationDetailDto>;

internal sealed class GetConversationHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<GetConversationQuery, ConversationDetailDto>
{
    public async Task<ConversationDetailDto> Handle(GetConversationQuery request, CancellationToken cancellationToken)
    {
        var conversation = await db.WhatsAppConversations.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ConversationId && c.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(WhatsAppConversation), request.ConversationId);
        return await InboxQueries.DetailAsync(db, storage, conversation, time.GetUtcNow(), cancellationToken);
    }
}

public sealed record GetInboxSummaryQuery : IRequest<WhatsAppInboxSummaryDto>;

internal sealed class GetInboxSummaryHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetInboxSummaryQuery, WhatsAppInboxSummaryDto>
{
    public async Task<WhatsAppInboxSummaryDto> Handle(GetInboxSummaryQuery request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var connected = await db.WhatsAppAccounts.AnyAsync(a => a.AgencyId == agencyId && a.Status == WhatsAppAccountStatus.Connected, cancellationToken);
        var hasHistory = connected || await db.WhatsAppConversations.AnyAsync(c => c.AgencyId == agencyId, cancellationToken);
        if (!hasHistory) return new WhatsAppInboxSummaryDto(false, 0, 0);
        var open = db.WhatsAppConversations.Where(c => c.AgencyId == agencyId && c.Status != ConversationStatus.Closed);
        return new WhatsAppInboxSummaryDto(
            connected,
            await open.CountAsync(c => c.UnreadCount > 0, cancellationToken),
            await open.CountAsync(c => c.Status == ConversationStatus.NeedsReply, cancellationToken));
    }
}

// ── Commands (Editor/Owner, enforced by the endpoint policy) ──────────────────

public sealed record SendWhatsAppReplyCommand(Guid ConversationId, string Text) : IRequest<ConversationDetailDto>;

internal sealed class SendWhatsAppReplyValidator : AbstractValidator<SendWhatsAppReplyCommand>
{
    public SendWhatsAppReplyValidator() =>
        RuleFor(x => x.Text).NotEmpty().WithMessage("Write a message first.")
            .MaximumLength(WhatsAppMessage.MaxTextLength).WithMessage($"WhatsApp messages are limited to {WhatsAppMessage.MaxTextLength} characters.");
}

internal sealed class SendWhatsAppReplyHandler(IApplicationDbContext db, ICurrentUser currentUser, WhatsAppSending sending, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<SendWhatsAppReplyCommand, ConversationDetailDto>
{
    public async Task<ConversationDetailDto> Handle(SendWhatsAppReplyCommand request, CancellationToken cancellationToken)
    {
        var conversation = await InboxQueries.LoadAsync(db, currentUser.AgencyId, request.ConversationId, cancellationToken);
        var now = time.GetUtcNow();
        Guard(conversation, now);

        var message = WhatsAppMessage.Outgoing(conversation.AgencyId, conversation.Id, MessageAuthor.Staff, currentUser.UserId, request.Text, now);
        db.WhatsAppMessages.Add(message);
        await sending.SendAsync(conversation, message, cancellationToken);
        conversation.MarkRead();
        await db.SaveChangesAsync(cancellationToken);
        return await InboxQueries.DetailAsync(db, storage, conversation, time.GetUtcNow(), cancellationToken);
    }

    internal static void Guard(WhatsAppConversation conversation, DateTimeOffset now)
    {
        if (conversation.IsOptedOut)
            throw new ConflictException("This customer asked not to be messaged, so replies are switched off for this chat.");
        if (!conversation.IsWindowOpen(now))
            throw new ConflictException("It's been more than 24 hours since the customer's last message. WhatsApp only allows an approved follow-up now.");
    }
}

/// <summary>Sends an assistant suggestion, as is or edited.</summary>
public sealed record SendSuggestionCommand(Guid ConversationId, Guid MessageId, string? Text) : IRequest<ConversationDetailDto>;

internal sealed class SendSuggestionHandler(IApplicationDbContext db, ICurrentUser currentUser, WhatsAppSending sending, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<SendSuggestionCommand, ConversationDetailDto>
{
    public async Task<ConversationDetailDto> Handle(SendSuggestionCommand request, CancellationToken cancellationToken)
    {
        var conversation = await InboxQueries.LoadAsync(db, currentUser.AgencyId, request.ConversationId, cancellationToken);
        var message = await db.WhatsAppMessages.SingleOrDefaultAsync(m => m.Id == request.MessageId && m.ConversationId == conversation.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(WhatsAppMessage), request.MessageId);
        var now = time.GetUtcNow();
        SendWhatsAppReplyHandler.Guard(conversation, now);

        message.ApproveSuggestion(request.Text, currentUser.UserId, now);
        await sending.SendAsync(conversation, message, cancellationToken);
        conversation.MarkRead();
        await db.SaveChangesAsync(cancellationToken);
        return await InboxQueries.DetailAsync(db, storage, conversation, time.GetUtcNow(), cancellationToken);
    }
}

public sealed record DiscardSuggestionCommand(Guid ConversationId, Guid MessageId) : IRequest<ConversationDetailDto>;

internal sealed class DiscardSuggestionHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<DiscardSuggestionCommand, ConversationDetailDto>
{
    public async Task<ConversationDetailDto> Handle(DiscardSuggestionCommand request, CancellationToken cancellationToken)
    {
        var conversation = await InboxQueries.LoadAsync(db, currentUser.AgencyId, request.ConversationId, cancellationToken);
        var message = await db.WhatsAppMessages.SingleOrDefaultAsync(m => m.Id == request.MessageId && m.ConversationId == conversation.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(WhatsAppMessage), request.MessageId);
        message.Discard(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await InboxQueries.DetailAsync(db, storage, conversation, time.GetUtcNow(), cancellationToken);
    }
}

/// <summary>"Take over" (pause the assistant in this chat) or "Hand back to AI".</summary>
public sealed record SetConversationAiCommand(Guid ConversationId, bool Paused) : IRequest<ConversationDetailDto>;

internal sealed class SetConversationAiHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<SetConversationAiCommand, ConversationDetailDto>
{
    public async Task<ConversationDetailDto> Handle(SetConversationAiCommand request, CancellationToken cancellationToken)
    {
        var conversation = await InboxQueries.LoadAsync(db, currentUser.AgencyId, request.ConversationId, cancellationToken);
        if (request.Paused) conversation.Pause("A team member took over.");
        else conversation.Resume();
        await db.SaveChangesAsync(cancellationToken);
        return await InboxQueries.DetailAsync(db, storage, conversation, time.GetUtcNow(), cancellationToken);
    }
}

/// <summary>Status, assignment and lead details. Null fields are left as they are.</summary>
public sealed record UpdateConversationCommand(
    Guid ConversationId,
    ConversationStatus? Status = null,
    LeadStatus? LeadStatus = null,
    WhatsAppLead? Lead = null,
    Guid? AssignedUserId = null,
    bool Unassign = false,
    bool? FollowUpOptIn = null) : IRequest<ConversationDetailDto>;

internal sealed class UpdateConversationValidator : AbstractValidator<UpdateConversationCommand>
{
    public UpdateConversationValidator()
    {
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.LeadStatus).IsInEnum().When(x => x.LeadStatus is not null);
        When(x => x.Lead is not null, () =>
        {
            RuleFor(x => x.Lead!.Notes).MaximumLength(WhatsAppLead.MaxNotesLength);
            RuleFor(x => x.Lead!.GroupSize).InclusiveBetween(1, 500).When(x => x.Lead!.GroupSize is not null).WithMessage("Group size is 1 to 500 people.");
        });
    }
}

internal sealed class UpdateConversationHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage, TimeProvider time)
    : IRequestHandler<UpdateConversationCommand, ConversationDetailDto>
{
    public async Task<ConversationDetailDto> Handle(UpdateConversationCommand request, CancellationToken cancellationToken)
    {
        var conversation = await InboxQueries.LoadAsync(db, currentUser.AgencyId, request.ConversationId, cancellationToken);
        if (request.Status is { } status) conversation.SetStatus(status);
        conversation.UpdateLead(request.Lead, request.LeadStatus);
        if (request.Unassign) conversation.Assign(null);
        else if (request.AssignedUserId is { } userId)
        {
            var member = await db.AgencyUsers.AnyAsync(u => u.Id == userId && u.AgencyId == currentUser.AgencyId, cancellationToken);
            if (!member) throw new NotFoundException("Team member", userId);
            conversation.Assign(userId);
        }
        if (request.FollowUpOptIn is { } optIn) conversation.SetFollowUpOptIn(optIn);
        await db.SaveChangesAsync(cancellationToken);
        return await InboxQueries.DetailAsync(db, storage, conversation, time.GetUtcNow(), cancellationToken);
    }
}

public sealed record MarkConversationReadCommand(Guid ConversationId) : IRequest;

internal sealed class MarkConversationReadHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<MarkConversationReadCommand>
{
    public async Task Handle(MarkConversationReadCommand request, CancellationToken cancellationToken)
    {
        var conversation = await InboxQueries.LoadAsync(db, currentUser.AgencyId, request.ConversationId, cancellationToken);
        if (conversation.UnreadCount == 0) return;
        conversation.MarkRead();
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>A customer's photo or voice note, for signed-in team members of the agency only.</summary>
public sealed record GetWhatsAppMediaQuery(Guid MessageId) : IRequest<WhatsAppMediaFile>;

public sealed record WhatsAppMediaFile(Stream Content, string ContentType);

internal sealed class GetWhatsAppMediaHandler(IApplicationDbContext db, ICurrentUser currentUser, IMediaStorage storage)
    : IRequestHandler<GetWhatsAppMediaQuery, WhatsAppMediaFile>
{
    public async Task<WhatsAppMediaFile> Handle(GetWhatsAppMediaQuery request, CancellationToken cancellationToken)
    {
        var file = await (from m in db.WhatsAppMessages.AsNoTracking()
                          join f in db.MediaFiles.AsNoTracking() on m.MediaFileId equals f.Id
                          where m.Id == request.MessageId && m.AgencyId == currentUser.AgencyId
                          select new { f.RelativePath, f.ContentType }).SingleOrDefaultAsync(cancellationToken)
                   ?? throw new NotFoundException("File", request.MessageId);
        var stream = storage.OpenRead(file.RelativePath) ?? throw new NotFoundException("File", request.MessageId);
        return new WhatsAppMediaFile(stream, file.ContentType);
    }
}
