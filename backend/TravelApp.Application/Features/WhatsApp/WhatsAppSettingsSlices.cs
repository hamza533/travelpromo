using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp;

/// <summary>
/// The WhatsApp tab in Settings. <see cref="InternationalNumber"/> is the profile number in the form
/// WhatsApp needs (null = missing or not convertible); <see cref="PreviewUrl"/> shows what a chat link looks like.
/// </summary>
public sealed record WhatsAppSettingsDto(
    bool LinksEnabled,
    string LinkMessageTemplate,
    string DefaultLinkMessageTemplate,
    bool StatusShareEnabled,
    string? Number,
    string? CountryCode,
    string? InternationalNumber,
    string? PreviewMessage,
    string? PreviewUrl,
    bool ClickToChatAdsEnabled,
    string? AdGreeting,
    string DefaultAdGreeting);

// ── Read ──────────────────────────────────────────────────────────────────────

public sealed record GetWhatsAppSettingsQuery : IRequest<WhatsAppSettingsDto>;

internal sealed class GetWhatsAppSettingsHandler(IApplicationDbContext db, ICurrentUser currentUser, WhatsAppLinks links)
    : IRequestHandler<GetWhatsAppSettingsQuery, WhatsAppSettingsDto>
{
    public Task<WhatsAppSettingsDto> Handle(GetWhatsAppSettingsQuery request, CancellationToken cancellationToken) =>
        WhatsAppSettingsMapping.ToDtoAsync(db, links, currentUser.AgencyId, cancellationToken);
}

internal static class WhatsAppSettingsMapping
{
    public static async Task<WhatsAppSettingsDto> ToDtoAsync(IApplicationDbContext db, WhatsAppLinks links, Guid agencyId, CancellationToken ct)
    {
        var context = await links.LoadAsync(agencyId, ct);
        var profile = await db.Agencies.AsNoTracking().Where(a => a.Id == agencyId)
            .Select(a => new { a.WhatsAppNumber, a.CountryCode }).SingleAsync(ct);
        // Preview with the newest tour, or a sample when the catalog is empty.
        var tour = await db.Tours.AsNoTracking().Where(t => t.AgencyId == agencyId).OrderByDescending(t => t.UpdatedAt)
            .Select(t => new { t.Title, t.RefCode }).FirstOrDefaultAsync(ct);
        var preview = WhatsAppLinks.Build(context, tour?.Title ?? "5 Days in Hunza", tour?.RefCode ?? "T4A21C");
        var s = context.Settings;
        return new WhatsAppSettingsDto(
            s.LinksEnabled, s.LinkMessageTemplate, WhatsAppLink.DefaultTemplate, s.StatusShareEnabled,
            profile.WhatsAppNumber, profile.CountryCode, context.InternationalNumber, preview?.Message, preview?.Url,
            s.ClickToChatAdsEnabled, s.AdGreeting, AgencyWhatsAppSettings.DefaultAdGreeting);
    }
}

// ── Save (Owner only, enforced by the endpoint policy) ────────────────────────

public sealed record UpdateWhatsAppSettingsCommand(
    bool LinksEnabled,
    string? LinkMessageTemplate,
    bool StatusShareEnabled,
    // Null = keep the saved value (each card can be saved on its own).
    bool? ClickToChatAdsEnabled = null,
    string? AdGreeting = null) : IRequest<WhatsAppSettingsDto>;

internal sealed class UpdateWhatsAppSettingsValidator : AbstractValidator<UpdateWhatsAppSettingsCommand>
{
    public UpdateWhatsAppSettingsValidator()
    {
        RuleFor(x => x.LinkMessageTemplate).MaximumLength(WhatsAppLink.MaxTemplateLength)
            .WithMessage($"Keep the message under {WhatsAppLink.MaxTemplateLength} characters.");
        RuleFor(x => x.AdGreeting).MaximumLength(AgencyWhatsAppSettings.MaxGreetingLength)
            .WithMessage($"Keep the greeting under {AgencyWhatsAppSettings.MaxGreetingLength} characters.");
    }
}

internal sealed class UpdateWhatsAppSettingsHandler(IApplicationDbContext db, ICurrentUser currentUser, WhatsAppLinks links, TimeProvider time)
    : IRequestHandler<UpdateWhatsAppSettingsCommand, WhatsAppSettingsDto>
{
    public async Task<WhatsAppSettingsDto> Handle(UpdateWhatsAppSettingsCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var now = time.GetUtcNow();
        if (request.LinksEnabled || request.ClickToChatAdsEnabled == true)
        {
            var context = await links.LoadAsync(agencyId, cancellationToken);
            if (context.InternationalNumber is null)
                throw new ValidationException([new ValidationFailure(request.LinksEnabled ? nameof(request.LinksEnabled) : nameof(request.ClickToChatAdsEnabled), WhatsAppLinks.NoNumber)]);
        }

        var settings = await db.AgencyWhatsAppSettings.SingleOrDefaultAsync(s => s.AgencyId == agencyId, cancellationToken);
        if (settings is null)
        {
            settings = AgencyWhatsAppSettings.CreateDefault(agencyId, now);
            db.AgencyWhatsAppSettings.Add(settings);
        }
        settings.UpdateLinks(request.LinksEnabled, request.LinkMessageTemplate, request.StatusShareEnabled, currentUser.UserId, now);
        settings.UpdateChatAds(request.ClickToChatAdsEnabled ?? settings.ClickToChatAdsEnabled, request.AdGreeting ?? settings.AdGreeting, currentUser.UserId, now);
        await db.SaveChangesAsync(cancellationToken);
        return await WhatsAppSettingsMapping.ToDtoAsync(db, links, agencyId, cancellationToken);
    }
}

// ── Links for a post / a tour ─────────────────────────────────────────────────

public sealed record GetPostWhatsAppLinkQuery(Guid PostId) : IRequest<WhatsAppLinkDto>;

internal sealed class GetPostWhatsAppLinkHandler(ICurrentUser currentUser, WhatsAppLinks links) : IRequestHandler<GetPostWhatsAppLinkQuery, WhatsAppLinkDto>
{
    public async Task<WhatsAppLinkDto> Handle(GetPostWhatsAppLinkQuery request, CancellationToken cancellationToken)
    {
        var (link, reason) = await links.ForPostAsync(currentUser.AgencyId, request.PostId, cancellationToken);
        return link is null ? WhatsAppLinkDto.Unavailable(reason!) : WhatsAppLinkDto.From(link);
    }
}

public sealed record GetTourWhatsAppLinkQuery(Guid TourId) : IRequest<WhatsAppLinkDto>;

internal sealed class GetTourWhatsAppLinkHandler(ICurrentUser currentUser, WhatsAppLinks links) : IRequestHandler<GetTourWhatsAppLinkQuery, WhatsAppLinkDto>
{
    public async Task<WhatsAppLinkDto> Handle(GetTourWhatsAppLinkQuery request, CancellationToken cancellationToken)
    {
        var (link, reason) = await links.ForTourAsync(currentUser.AgencyId, request.TourId, cancellationToken);
        return link is null ? WhatsAppLinkDto.Unavailable(reason!) : WhatsAppLinkDto.From(link);
    }
}

// ── AI assistant card (Owner only, enforced by the endpoint policy) ───────────

/// <summary>
/// The assistant's settings. Times are local to the agency's time zone ("HH:mm"); days are a bit
/// mask (bit 0 = Sunday). <see cref="Connected"/> / <see cref="ModelAvailable"/> say whether it can run.
/// </summary>
public sealed record WhatsAppAssistantDto(
    AssistantMode Mode,
    bool VoiceNotesEnabled,
    string? KnowledgeText,
    string? HandoverMessage,
    string? AfterHoursMessage,
    string DefaultHandoverMessage,
    string DefaultAfterHoursMessage,
    int MaxAiRepliesBeforeHandover,
    bool NotifyByEmailOnHandover,
    int OpenDays,
    string? OpensAt,
    string? ClosesAt,
    string TimeZone,
    bool Connected,
    bool ModelAvailable,
    bool UsesOwnModel);

public sealed record GetWhatsAppAssistantQuery : IRequest<WhatsAppAssistantDto>;

internal sealed class GetWhatsAppAssistantHandler(IApplicationDbContext db, ICurrentUser currentUser, IAiTargetResolver targets, TimeProvider time)
    : IRequestHandler<GetWhatsAppAssistantQuery, WhatsAppAssistantDto>
{
    public Task<WhatsAppAssistantDto> Handle(GetWhatsAppAssistantQuery request, CancellationToken cancellationToken) =>
        AssistantMapping.ToDtoAsync(db, targets, currentUser.AgencyId, time.GetUtcNow(), cancellationToken);
}

internal static class AssistantMapping
{
    public static async Task<WhatsAppAssistantDto> ToDtoAsync(IApplicationDbContext db, IAiTargetResolver targets, Guid agencyId, DateTimeOffset now, CancellationToken ct)
    {
        var s = await db.AgencyWhatsAppSettings.AsNoTracking().SingleOrDefaultAsync(x => x.AgencyId == agencyId, ct)
                ?? AgencyWhatsAppSettings.CreateDefault(agencyId, now);
        var zone = await db.Agencies.AsNoTracking().Where(a => a.Id == agencyId).Select(a => a.Preferences.TimeZone).SingleAsync(ct);
        var connected = await db.WhatsAppAccounts.AnyAsync(a => a.AgencyId == agencyId && a.Status == Domain.WhatsApp.WhatsAppAccountStatus.Connected, ct);
        var chain = await targets.ResolveAsync(agencyId, AiTask.Chat, ct);
        return new WhatsAppAssistantDto(
            s.AssistantMode, s.VoiceNotesEnabled, s.KnowledgeText, s.HandoverMessage, s.AfterHoursMessage,
            AgencyWhatsAppSettings.DefaultHandoverMessage, AgencyWhatsAppSettings.DefaultAfterHoursMessage,
            s.MaxAiRepliesBeforeHandover, s.NotifyByEmailOnHandover, s.OpenDays,
            s.OpensAt?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            s.ClosesAt?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            zone, connected, chain is not null, chain is { IsBuiltIn: false });
    }
}

public sealed record UpdateWhatsAppAssistantCommand(
    AssistantMode Mode,
    bool VoiceNotesEnabled,
    string? KnowledgeText,
    string? HandoverMessage,
    string? AfterHoursMessage,
    int MaxAiRepliesBeforeHandover,
    bool NotifyByEmailOnHandover,
    int OpenDays,
    string? OpensAt,
    string? ClosesAt) : IRequest<WhatsAppAssistantDto>;

internal sealed class UpdateWhatsAppAssistantValidator : AbstractValidator<UpdateWhatsAppAssistantCommand>
{
    public UpdateWhatsAppAssistantValidator()
    {
        RuleFor(x => x.Mode).IsInEnum().WithMessage("Choose how the assistant should work.");
        RuleFor(x => x.KnowledgeText).MaximumLength(AgencyWhatsAppSettings.MaxKnowledgeLength).WithMessage("Keep the notes under 10,000 characters.");
        RuleFor(x => x.HandoverMessage).MaximumLength(AgencyWhatsAppSettings.MaxMessageLength).WithMessage("Keep it under 500 characters.");
        RuleFor(x => x.AfterHoursMessage).MaximumLength(AgencyWhatsAppSettings.MaxMessageLength).WithMessage("Keep it under 500 characters.");
        RuleFor(x => x.MaxAiRepliesBeforeHandover).InclusiveBetween(1, 50).WithMessage("Choose 1 to 50 replies.");
        RuleFor(x => x.OpenDays).InclusiveBetween(0, 127).WithMessage("Choose the days your team works.");
        RuleFor(x => x.OpensAt).Must(BeTime).WithMessage("Use a time like 09:00.");
        RuleFor(x => x.ClosesAt).Must(BeTime).WithMessage("Use a time like 21:00.");
    }

    private static bool BeTime(string? value) => string.IsNullOrWhiteSpace(value) || UpdateWhatsAppAssistantHandler.ParseTime(value) is not null;
}

internal sealed class UpdateWhatsAppAssistantHandler(IApplicationDbContext db, ICurrentUser currentUser, IAiTargetResolver targets, TimeProvider time)
    : IRequestHandler<UpdateWhatsAppAssistantCommand, WhatsAppAssistantDto>
{
    public async Task<WhatsAppAssistantDto> Handle(UpdateWhatsAppAssistantCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var now = time.GetUtcNow();
        if (request.Mode != AssistantMode.Off)
        {
            var connected = await db.WhatsAppAccounts.AnyAsync(a => a.AgencyId == agencyId && a.Status == Domain.WhatsApp.WhatsAppAccountStatus.Connected, cancellationToken);
            if (!connected) throw new ValidationException([new ValidationFailure(nameof(request.Mode), "Connect your WhatsApp Business number first.")]);
            if (await targets.ResolveAsync(agencyId, AiTask.Chat, cancellationToken) is null)
                throw new ValidationException([new ValidationFailure(nameof(request.Mode), "No AI model is available for the assistant yet. Choose your own model in Settings → AI model.")]);
        }

        var settings = await db.AgencyWhatsAppSettings.SingleOrDefaultAsync(s => s.AgencyId == agencyId, cancellationToken);
        if (settings is null)
        {
            settings = AgencyWhatsAppSettings.CreateDefault(agencyId, now);
            db.AgencyWhatsAppSettings.Add(settings);
        }
        settings.UpdateAssistant(request.Mode, request.VoiceNotesEnabled, request.KnowledgeText, request.HandoverMessage, request.AfterHoursMessage,
            request.MaxAiRepliesBeforeHandover, request.NotifyByEmailOnHandover, request.OpenDays, ParseTime(request.OpensAt), ParseTime(request.ClosesAt),
            currentUser.UserId, now);
        await db.SaveChangesAsync(cancellationToken);
        return await AssistantMapping.ToDtoAsync(db, targets, agencyId, now, cancellationToken);
    }

    internal static TimeOnly? ParseTime(string? value) =>
        TimeOnly.TryParseExact(value?.Trim(), ["HH:mm", "H:mm"], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t) ? t : null;
}
