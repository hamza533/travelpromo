using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.Settings;

/// <summary>Content defaults the AI and the editors apply to every new post.</summary>
public sealed record UpdatePreferencesCommand(
    string CaptionLanguage,
    ToneOfVoice ToneOfVoice,
    string DefaultCurrency,
    string TimeZone,
    IReadOnlyList<string>? DefaultHashtags,
    string DefaultCallToAction,
    bool UseEmojis,
    bool AllowGenerativeVideo,
    // Null keeps the current limit (older clients don't send it).
    int? MonthlyAiClipLimit = null) : IRequest<PreferencesDto>;

internal sealed class UpdatePreferencesValidator : AbstractValidator<UpdatePreferencesCommand>
{
    public UpdatePreferencesValidator()
    {
        RuleFor(x => x.CaptionLanguage).NotEmpty().MaximumLength(40).Matches(@"^[\p{L} ()-]+$").WithMessage("Use a language name, e.g. English.");
        RuleFor(x => x.ToneOfVoice).IsInEnum();
        RuleFor(x => x.DefaultCurrency).NotEmpty().Matches("^[A-Za-z]{3}$").WithMessage("Use an ISO 4217 code, e.g. USD.");
        RuleFor(x => x.TimeZone).NotEmpty().Must(AgencyPreferences.IsKnownTimeZone).WithMessage("Pick a time zone from the list.");
        RuleFor(x => x.DefaultHashtags).Must(h => h is null || h.Count <= 15).WithMessage("At most 15 default hashtags.");
        RuleForEach(x => x.DefaultHashtags).MaximumLength(50).Matches(@"^#?[\p{L}\p{N}_]+$").WithMessage("Hashtags can't contain spaces or punctuation.");
        RuleFor(x => x.DefaultCallToAction).NotEmpty().MaximumLength(40);
        RuleFor(x => x.MonthlyAiClipLimit).InclusiveBetween(0, AgencyPreferences.MaxMonthlyAiClipLimit);
    }
}

internal sealed class UpdatePreferencesHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<UpdatePreferencesCommand, PreferencesDto>
{
    public async Task<PreferencesDto> Handle(UpdatePreferencesCommand request, CancellationToken cancellationToken)
    {
        var agency = await db.Agencies.SingleOrDefaultAsync(a => a.Id == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Agency), currentUser.AgencyId);

        agency.Preferences.Update(
            request.CaptionLanguage,
            request.ToneOfVoice,
            request.DefaultCurrency,
            request.TimeZone,
            request.DefaultHashtags ?? [],
            request.DefaultCallToAction,
            request.UseEmojis,
            request.AllowGenerativeVideo,
            request.MonthlyAiClipLimit);
        agency.Touch(time.GetUtcNow());

        await db.SaveChangesAsync(cancellationToken);
        return PreferencesDto.From(agency.Preferences);
    }
}
