using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.Settings;

public sealed record AgencyProfileDto(
    string Name,
    string? Tagline,
    string? ContactPhone,
    string? WhatsAppNumber,
    string? Website,
    string? Email,
    string? City,
    string? CountryCode)
{
    public static AgencyProfileDto From(Agency a) => new(a.Name, a.Tagline, a.ContactPhone, a.WhatsAppNumber, a.Website, a.Email, a.City, a.CountryCode);
}

public sealed record PreferencesDto(
    string CaptionLanguage,
    ToneOfVoice ToneOfVoice,
    string DefaultCurrency,
    string TimeZone,
    IReadOnlyList<string> DefaultHashtags,
    string DefaultCallToAction,
    bool UseEmojis,
    bool AllowGenerativeVideo,
    int MonthlyAiClipLimit)
{
    public static PreferencesDto From(AgencyPreferences p) => new(
        p.CaptionLanguage, p.ToneOfVoice, p.DefaultCurrency, p.TimeZone, p.DefaultHashtags,
        p.DefaultCallToAction, p.UseEmojis, p.AllowGenerativeVideo, p.MonthlyAiClipLimit);
}

public sealed record StorageUsageDto(long UsedBytes, long QuotaBytes)
{
    public static StorageUsageDto From(StorageUsage usage) => new(usage.UsedBytes, usage.QuotaBytes);
}

public sealed record AgencySettingsDto(AgencyProfileDto Profile, PreferencesDto Preferences, StorageUsageDto Storage);

public sealed record GetSettingsQuery : IRequest<AgencySettingsDto>;

internal sealed class GetSettingsHandler(IApplicationDbContext db, ICurrentUser currentUser, StorageQuota quota)
    : IRequestHandler<GetSettingsQuery, AgencySettingsDto>
{
    public async Task<AgencySettingsDto> Handle(GetSettingsQuery request, CancellationToken cancellationToken)
    {
        var agency = await db.Agencies.AsNoTracking().SingleOrDefaultAsync(a => a.Id == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Agency), currentUser.AgencyId);
        var usage = await quota.GetUsageAsync(agency.Id, cancellationToken);

        return new AgencySettingsDto(AgencyProfileDto.From(agency), PreferencesDto.From(agency.Preferences), StorageUsageDto.From(usage));
    }
}
