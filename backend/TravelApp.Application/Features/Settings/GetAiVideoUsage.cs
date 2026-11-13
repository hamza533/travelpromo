using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Features.Campaigns;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.Settings;

/// <summary>What the studio and Preferences show about paid AI footage this month.</summary>
public sealed record AiVideoUsageDto(
    bool Allowed,
    int MonthlyLimit,
    int ClipsUsed,
    int ClipsGenerated,
    int SecondsGenerated,
    int Remaining,
    int ClipsPerRound,
    int MaxClipsPerRound,
    int ClipSeconds,
    decimal PricePerSecondUsd,
    decimal EstimatedCostPerRoundUsd,
    decimal EstimatedSpendThisMonthUsd);

public sealed record GetAiVideoUsageQuery : IRequest<AiVideoUsageDto>;

internal sealed class GetAiVideoUsageHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetAiVideoUsageQuery, AiVideoUsageDto>
{
    public async Task<AiVideoUsageDto> Handle(GetAiVideoUsageQuery request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var prefs = await db.Agencies.AsNoTracking().Where(a => a.Id == agencyId)
            .Select(a => new { a.Preferences.AllowGenerativeVideo, a.Preferences.MonthlyAiClipLimit })
            .SingleAsync(cancellationToken);
        var month = AiVideoUsage.MonthOf(time.GetUtcNow());
        var usage = await db.AiVideoUsages.AsNoTracking().SingleOrDefaultAsync(u => u.AgencyId == agencyId && u.Month == month, cancellationToken);

        var used = usage?.ClipsUsed ?? 0;
        var remaining = Math.Max(0, prefs.MonthlyAiClipLimit - used);
        var nextRound = AiFootage.ClipsForRound(remaining); // same rule the reservation uses
        return new AiVideoUsageDto(
            prefs.AllowGenerativeVideo,
            prefs.MonthlyAiClipLimit,
            used,
            usage?.ClipsGenerated ?? 0,
            usage?.SecondsGenerated ?? 0,
            remaining,
            nextRound,
            AiFootage.MaxClipsPerRound,
            AiFootage.ClipSeconds,
            AiFootage.PricePerSecondUsd,
            AiFootage.EstimateUsd(nextRound),
            (usage?.SecondsGenerated ?? 0) * AiFootage.PricePerSecondUsd);
    }
}
