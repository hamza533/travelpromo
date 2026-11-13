using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Campaigns;

namespace TravelApp.Application.Features.Webhooks;

/// <summary>
/// n8n callback after each render of a round, so the studio shows drafts as they finish instead of
/// all at once. <see cref="Post"/> is null when that render failed. The round stays Generating until
/// content-ready, which adds anything missed here and completes (or fails) the round.
/// </summary>
public sealed record PostReadyWebhookCommand(Guid CampaignId, int GenerationRound, GeneratedPost? Post) : IRequest<WebhookAck>;

internal sealed class PostReadyWebhookValidator : AbstractValidator<PostReadyWebhookCommand>
{
    public PostReadyWebhookValidator()
    {
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.GenerationRound).GreaterThan(0);
        RuleFor(x => x.Post!).SetValidator(new GeneratedPostValidator()).When(x => x.Post is not null);
    }
}

internal sealed class PostReadyWebhookHandler(
    IApplicationDbContext db,
    IMediaStorage storage,
    TimeProvider time,
    ILogger<PostReadyWebhookHandler> logger) : IRequestHandler<PostReadyWebhookCommand, WebhookAck>
{
    public async Task<WebhookAck> Handle(PostReadyWebhookCommand request, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.AsNoTracking().SingleOrDefaultAsync(c => c.Id == request.CampaignId, cancellationToken)
            ?? throw new NotFoundException(nameof(Campaign), request.CampaignId);

        if (request.Post is null) return WebhookAck.Ignored("That render failed; nothing to add.");
        if (!campaign.IsCurrentRound(request.GenerationRound) || !campaign.IsGenerating)
            return WebhookAck.Ignored($"Campaign is {campaign.Status} at round {campaign.GenerationRound}.");

        var problems = new List<string>();
        var added = await RenderedPosts.AddAsync(db, storage, campaign, request.GenerationRound, request.Post, time.GetUtcNow(), problems, cancellationToken);
        if (!added)
        {
            logger.LogWarning("Campaign {CampaignId} round {Round}: skipped post: {Problems}", campaign.Id, request.GenerationRound, string.Join("; ", problems));
            return WebhookAck.Ignored("The post's files couldn't be used.");
        }

        await db.SaveChangesAsync(cancellationToken);
        return WebhookAck.Accepted();
    }
}
