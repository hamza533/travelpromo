using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Insights;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Webhooks;

/// <summary>n8n callback after the Meta publish workflow finishes one publication.</summary>
public sealed record PublishResultWebhookCommand(
    Guid PublicationId,
    bool Succeeded,
    string? Error,
    string? FacebookPostId,
    string? InstagramMediaId,
    string? MetaAdId) : IRequest<WebhookAck>;

internal sealed class PublishResultWebhookValidator : AbstractValidator<PublishResultWebhookCommand>
{
    public PublishResultWebhookValidator()
    {
        RuleFor(x => x.PublicationId).NotEmpty();
        RuleFor(x => x.Error).MaximumLength(2000);
        RuleFor(x => x.FacebookPostId).MaximumLength(128);
        RuleFor(x => x.InstagramMediaId).MaximumLength(128);
        RuleFor(x => x.MetaAdId).MaximumLength(128);
    }
}

internal sealed class PublishResultWebhookHandler(
    IApplicationDbContext db,
    TimeProvider time,
    ILogger<PublishResultWebhookHandler> logger) : IRequestHandler<PublishResultWebhookCommand, WebhookAck>
{
    public async Task<WebhookAck> Handle(PublishResultWebhookCommand request, CancellationToken cancellationToken)
    {
        var publication = await db.Publications.SingleOrDefaultAsync(p => p.Id == request.PublicationId, cancellationToken)
            ?? throw new NotFoundException(nameof(Publication), request.PublicationId);

        // Duplicate delivery, or a result arriving after the timeout already failed it.
        if (publication.Status != PublicationStatus.Publishing)
        {
            logger.LogInformation("Ignoring publish-result for publication {PublicationId} in status {Status}", publication.Id, publication.Status);
            return WebhookAck.Ignored($"Publication is {publication.Status}.");
        }

        var error = request.Succeeded ? null : request.Error ?? "Publishing failed without an error message.";
        var now = time.GetUtcNow();
        publication.RecordResult(request.FacebookPostId, request.InstagramMediaId, request.MetaAdId, error, now);
        await db.SaveChangesAsync(cancellationToken);

        // A created (paused) ad appears in the ads manager right away (safe against the sync adding it too).
        if (request.MetaAdId is { Length: > 0 } adId)
            await db.InsertPaidAdIfMissingAsync(PaidAd.FromPublication(publication.AgencyId, publication.Id, publication.PostId, publication.MetaAccountId, adId, publication.DailyBudget ?? 0, now), cancellationToken);
        return WebhookAck.Accepted();
    }
}
