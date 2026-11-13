using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Campaigns;

namespace TravelApp.Application.Features.Campaigns;

/// <summary>Human-in-the-loop: the client's notes start a new generation round.</summary>
public sealed record RequestRevisionCommand(Guid CampaignId, string Notes) : IRequest<CampaignStatusResponse>;

internal sealed class RequestRevisionValidator : AbstractValidator<RequestRevisionCommand>
{
    public RequestRevisionValidator()
    {
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.Notes).NotEmpty().MaximumLength(2000);
    }
}

internal sealed class RequestRevisionHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    GenerationTrigger generation,
    TimeProvider time) : IRequestHandler<RequestRevisionCommand, CampaignStatusResponse>
{
    public async Task<CampaignStatusResponse> Handle(RequestRevisionCommand request, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns
            .SingleOrDefaultAsync(c => c.Id == request.CampaignId && c.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Campaign), request.CampaignId);

        await generation.EnsureStorageForRoundAsync(campaign.AgencyId, campaign.Formats, cancellationToken);
        campaign.RequestRevision(request.Notes, time.GetUtcNow());
        await generation.ReserveAiClipsAsync(campaign, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        await generation.TriggerAsync(campaign);
        return CampaignStatusResponse.From(campaign);
    }
}
