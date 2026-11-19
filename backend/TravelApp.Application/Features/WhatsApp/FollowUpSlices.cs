using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.WhatsApp;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp;

public sealed record FollowUpTemplateDto(Guid Id, TemplatePurpose Purpose, TemplateCategory Category, string Body, TemplateStatus Status, string? RejectionReason);

/// <summary>Estimated price per follow-up for the agency's country (USD), when the server knows it.</summary>
public sealed record FollowUpRatesDto(string? CountryCode, decimal? Marketing, decimal? Utility, string RateCardUrl);

/// <summary>This calendar month's WhatsApp messages: replies (the first 1,000 a month are free) and follow-ups.</summary>
public sealed record WhatsAppMonthDto(int Replies, int FreeReplies, int FollowUps);

public sealed record FollowUpsDto(bool Enabled, bool Connected, IReadOnlyList<FollowUpTemplateDto> Templates, FollowUpRatesDto Rates, WhatsAppMonthDto ThisMonth);

internal static class FollowUpMapping
{
    public const int FreeRepliesPerMonth = 1000;

    public static async Task<FollowUpsDto> ToDtoAsync(IApplicationDbContext db, WhatsAppOptions options, Guid agencyId, DateTimeOffset now, CancellationToken ct)
    {
        var settings = await db.AgencyWhatsAppSettings.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == agencyId, ct);
        var account = await db.WhatsAppAccounts.AsNoTracking().SingleOrDefaultAsync(a => a.AgencyId == agencyId && a.Status == WhatsAppAccountStatus.Connected, ct);
        var templates = account is null ? [] : await db.WhatsAppTemplates.AsNoTracking()
            .Where(t => t.AgencyId == agencyId && t.WhatsAppAccountId == account.Id).OrderBy(t => t.Purpose).ToListAsync(ct);
        var country = await db.Agencies.AsNoTracking().Where(a => a.Id == agencyId).Select(a => a.CountryCode).SingleAsync(ct);
        options.Rates.TryGetValue(country ?? string.Empty, out var rate);

        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var sent = db.WhatsAppMessages.AsNoTracking().Where(m => m.AgencyId == agencyId && m.Direction == MessageDirection.Outbound
            && m.CreatedAt >= monthStart && (m.Status == MessageStatus.Sent || m.Status == MessageStatus.Delivered || m.Status == MessageStatus.Read));
        var replies = await sent.CountAsync(m => m.Type != "template" && m.Author != MessageAuthor.PhoneApp, ct);
        var followUps = await sent.CountAsync(m => m.Type == "template", ct);

        return new FollowUpsDto(
            settings?.FollowUpsEnabled ?? false,
            account is not null,
            [.. templates.Select(t => new FollowUpTemplateDto(t.Id, t.Purpose, t.Category, t.Body, t.Status, t.RejectionReason))],
            new FollowUpRatesDto(country, rate?.Marketing, rate?.Utility, options.RateCardUrl),
            new WhatsAppMonthDto(replies, FreeRepliesPerMonth, followUps));
    }
}

// ── Read ──────────────────────────────────────────────────────────────────────

public sealed record GetFollowUpsQuery : IRequest<FollowUpsDto>;

internal sealed class GetFollowUpsHandler(IApplicationDbContext db, ICurrentUser currentUser, IOptions<WhatsAppOptions> options, TimeProvider time)
    : IRequestHandler<GetFollowUpsQuery, FollowUpsDto>
{
    public Task<FollowUpsDto> Handle(GetFollowUpsQuery request, CancellationToken cancellationToken) =>
        FollowUpMapping.ToDtoAsync(db, options.Value, currentUser.AgencyId, time.GetUtcNow(), cancellationToken);
}

// ── Switch on/off, edit texts, send for approval (Owner) ──────────────────────

/// <summary>Null texts keep what's saved. Turning follow-ups on sends any new or changed text to Meta for approval.</summary>
public sealed record UpdateFollowUpsCommand(bool Enabled, string? StillInterestedText = null, string? EnquiryUpdateText = null) : IRequest<FollowUpsDto>;

internal sealed class UpdateFollowUpsValidator : AbstractValidator<UpdateFollowUpsCommand>
{
    public UpdateFollowUpsValidator()
    {
        RuleFor(x => x.StillInterestedText).MaximumLength(WhatsAppTemplate.MaxBodyLength);
        RuleFor(x => x.EnquiryUpdateText).MaximumLength(WhatsAppTemplate.MaxBodyLength);
    }
}

internal sealed class UpdateFollowUpsHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IWhatsAppClient client,
    WhatsAppSending sending,
    IOptions<WhatsAppOptions> options,
    TimeProvider time,
    ILogger<UpdateFollowUpsHandler> logger) : IRequestHandler<UpdateFollowUpsCommand, FollowUpsDto>
{
    public async Task<FollowUpsDto> Handle(UpdateFollowUpsCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var now = time.GetUtcNow();
        var account = await db.WhatsAppAccounts.SingleOrDefaultAsync(a => a.AgencyId == agencyId && a.Status == WhatsAppAccountStatus.Connected, cancellationToken);
        if (request.Enabled && account is null)
            throw new ValidationException([new ValidationFailure(nameof(request.Enabled), "Connect your WhatsApp Business number first.")]);

        var settings = await db.AgencyWhatsAppSettings.SingleOrDefaultAsync(s => s.AgencyId == agencyId, cancellationToken);
        if (settings is null)
        {
            settings = AgencyWhatsAppSettings.CreateDefault(agencyId, now);
            db.AgencyWhatsAppSettings.Add(settings);
        }
        settings.SetFollowUps(request.Enabled, currentUser.UserId, now);

        if (account is not null)
        {
            var templates = await db.WhatsAppTemplates.Where(t => t.AgencyId == agencyId && t.WhatsAppAccountId == account.Id).ToListAsync(cancellationToken);
            foreach (var (purpose, text) in new[] { (TemplatePurpose.StillInterested, request.StillInterestedText), (TemplatePurpose.EnquiryUpdate, request.EnquiryUpdateText) })
            {
                var template = templates.FirstOrDefault(t => t.Purpose == purpose);
                if (template is null)
                {
                    template = WhatsAppTemplate.Create(agencyId, account.Id, purpose, WhatsAppTemplate.NameFor(purpose, agencyId, now), "en", text, now);
                    db.WhatsAppTemplates.Add(template);
                    templates.Add(template);
                }
                else if (!string.IsNullOrWhiteSpace(text) && text.Trim() != template.Body)
                {
                    // Meta reviews each text once; a changed text goes in under a new name (same record).
                    template.Replace(WhatsAppTemplate.NameFor(purpose, agencyId, now), text, now);
                }
            }

            if (request.Enabled)
            {
                var (_, sender) = await sending.SenderForAsync(account.Id, cancellationToken);
                foreach (var template in templates.Where(t => t.Status == TemplateStatus.Draft))
                {
                    var examples = template.Purpose == TemplatePurpose.EnquiryUpdate
                        ? new[] { "Ayesha", "5 Days in Hunza", "seats are confirmed for 5 June" }
                        : ["Ayesha", "5 Days in Hunza"];
                    try
                    {
                        var id = await client.CreateTemplateAsync(account.WabaId, sender.AccessToken, template.Name,
                            template.Category == TemplateCategory.Marketing ? "MARKETING" : "UTILITY", template.Language, template.Body, examples, cancellationToken);
                        template.Submitted(id, now);
                    }
                    catch (UpstreamServiceException ex)
                    {
                        logger.LogWarning(ex, "Submitting WhatsApp template {Name} failed", template.Name);
                        template.SubmitFailed(ex.Message, now);
                    }
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return await FollowUpMapping.ToDtoAsync(db, options.Value, agencyId, now, cancellationToken);
    }
}

// ── Send a follow-up from the inbox (Editor/Owner) ────────────────────────────

/// <summary><see cref="UpdateText"/> fills {{3}} of the enquiry update (ignored for "still interested").</summary>
public sealed record SendFollowUpCommand(Guid ConversationId, TemplatePurpose Purpose, string? UpdateText = null) : IRequest<ConversationDetailDto>;

internal sealed class SendFollowUpValidator : AbstractValidator<SendFollowUpCommand>
{
    public SendFollowUpValidator()
    {
        RuleFor(x => x.Purpose).IsInEnum();
        RuleFor(x => x.UpdateText).NotEmpty().WithMessage("Write the update for the customer.").MaximumLength(500)
            .When(x => x.Purpose == TemplatePurpose.EnquiryUpdate);
    }
}

internal sealed class SendFollowUpHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IWhatsAppClient client,
    WhatsAppSending sending,
    IMediaStorage storage,
    TimeProvider time,
    ILogger<SendFollowUpHandler> logger) : IRequestHandler<SendFollowUpCommand, ConversationDetailDto>
{
    public async Task<ConversationDetailDto> Handle(SendFollowUpCommand request, CancellationToken cancellationToken)
    {
        var conversation = await InboxQueries.LoadAsync(db, currentUser.AgencyId, request.ConversationId, cancellationToken);
        var now = time.GetUtcNow();
        var enabled = await db.AgencyWhatsAppSettings.AsNoTracking().AnyAsync(s => s.AgencyId == conversation.AgencyId && s.FollowUpsEnabled, cancellationToken);
        if (!enabled) throw new ConflictException("Follow-ups are switched off. Turn them on in Settings → WhatsApp.");
        if (conversation.IsOptedOut) throw new ConflictException("This customer asked not to be messaged.");
        if (!conversation.FollowUpOptIn)
            throw new ConflictException("WhatsApp only allows follow-ups to customers who agreed to receive updates. Tick that in the lead details once they have.");

        var template = await db.WhatsAppTemplates.AsNoTracking().SingleOrDefaultAsync(t => t.AgencyId == conversation.AgencyId
            && t.WhatsAppAccountId == conversation.WhatsAppAccountId && t.Purpose == request.Purpose, cancellationToken);
        if (template is null || template.Status != TemplateStatus.Approved)
            throw new ConflictException("This follow-up isn't approved by Meta yet. Check its status in Settings → WhatsApp.");

        var tourTitle = conversation.SourceTourId is { } tourId
            ? await db.Tours.AsNoTracking().Where(t => t.Id == tourId).Select(t => t.Title).SingleOrDefaultAsync(cancellationToken)
            : null;
        var firstName = (conversation.Lead.Name ?? conversation.CustomerName)?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "there";
        string[] values = request.Purpose == TemplatePurpose.EnquiryUpdate
            ? [firstName, tourTitle ?? "your trip", request.UpdateText!.Trim().TrimEnd('.')]
            : [firstName, tourTitle ?? "travelling with us"];

        var message = WhatsAppMessage.Outgoing(conversation.AgencyId, conversation.Id, MessageAuthor.Staff, currentUser.UserId, template.Render(values), now,
            System.Text.Json.JsonSerializer.Serialize(new { template = template.Name, category = template.Category.ToString() }));
        message.MarkAsTemplate();
        db.WhatsAppMessages.Add(message);
        try
        {
            var (_, sender) = await sending.SenderForAsync(conversation.WhatsAppAccountId, cancellationToken);
            var wamid = await client.SendTemplateAsync(sender, WhatsAppSending.RecipientOf(conversation), template.Name, template.Language, values, cancellationToken);
            message.MarkSent(wamid, time.GetUtcNow());
            conversation.RecordOutbound(message.Preview, MessageAuthor.Staff, time.GetUtcNow());
        }
        catch (Exception ex) when (ex is UpstreamServiceException or ConflictException)
        {
            logger.LogWarning(ex, "Follow-up in conversation {ConversationId} failed", conversation.Id);
            message.MarkFailed(ex.Message, time.GetUtcNow());
        }
        await db.SaveChangesAsync(cancellationToken);
        return await InboxQueries.DetailAsync(db, storage, conversation, time.GetUtcNow(), cancellationToken);
    }
}

// ── Meta's verdict on a template (from the callback) ──────────────────────────

internal sealed class TemplateStatusObserver(IApplicationDbContext db, TimeProvider time, ILogger<TemplateStatusObserver> logger) : IWhatsAppEventObserver
{
    public async Task OnTemplateStatusAsync(TemplateStatusEvent e, CancellationToken ct)
    {
        var templates = await db.WhatsAppTemplates
            .Where(t => (e.TemplateId != null && t.MetaTemplateId == e.TemplateId) || (e.Name != null && t.Name == e.Name))
            .ToListAsync(ct);
        foreach (var template in templates) template.ApplyMetaStatus(e.Status, e.Reason, time.GetUtcNow());
        if (templates.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("WhatsApp template {Name} is now {Status}", e.Name, e.Status);
        }
    }
}
