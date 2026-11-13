using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Features.Posts;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Publications;

/// <summary>
/// Publishes a post now, or schedules it. <see cref="ScheduledForLocal"/> is a wall-clock time in
/// the agency's time zone (Settings → Preferences), e.g. 2026-11-06T09:30; null means now.
/// Publishing also saves the post to the library.
/// </summary>
public sealed record PublishPostCommand(
    Guid PostId,
    Guid MetaAccountId,
    bool PublishToFacebook,
    bool PublishToInstagram,
    string? CaptionOverride,
    bool CreateAd,
    decimal? DailyBudget,
    DateTime? ScheduledForLocal) : IRequest<PublicationDto>;

internal sealed class PublishPostValidator : AbstractValidator<PublishPostCommand>
{
    public PublishPostValidator()
    {
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.MetaAccountId).NotEmpty();
        RuleFor(x => x.CaptionOverride).MaximumLength(2200);
        RuleFor(x => x).Must(x => x.PublishToFacebook || x.PublishToInstagram || x.CreateAd)
            .WithName("publishToFacebook").WithMessage("Choose Facebook, Instagram or a paid ad.");
        RuleFor(x => x.DailyBudget).NotNull().GreaterThan(0).When(x => x.CreateAd)
            .WithMessage("A daily budget is required when creating an ad.");
    }
}

internal sealed class PublishPostHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    PublicationDispatcher dispatcher,
    TimeProvider time) : IRequestHandler<PublishPostCommand, PublicationDto>
{
    public async Task<PublicationDto> Handle(PublishPostCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var post = await db.Posts.SingleOrDefaultAsync(p => p.Id == request.PostId && p.AgencyId == agencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Post), request.PostId);
        var account = await db.MetaAccounts.SingleOrDefaultAsync(m => m.Id == request.MetaAccountId && m.AgencyId == agencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(MetaAccount), request.MetaAccountId);

        var now = time.GetUtcNow();
        if (account.IsTokenExpired(now))
            throw Invalid(nameof(request.MetaAccountId), "The Meta connection has expired. Reconnect the account first.");
        if (request.PublishToInstagram && account.InstagramBusinessAccountId is null)
            throw Invalid(nameof(request.PublishToInstagram), "This Page has no Instagram account connected.");
        if (request.CreateAd && account.AdAccountId is null)
            throw Invalid(nameof(request.CreateAd), "This Page has no ad account connected.");
        // Paid ads are built from a single video or photo; carousel ads need per-card links.
        if (request.CreateAd && post.Format is PostFormat.Story or PostFormat.Carousel)
            throw Invalid(nameof(request.CreateAd), $"{(post.Format == PostFormat.Story ? "Stories" : "Carousels")} can't be turned into ads here.");

        var scheduledForUtc = request.ScheduledForLocal is { } local
            ? await AgencyTime.ToUtcAsync(db, agencyId, local, "scheduledForLocal", cancellationToken)
            : now;
        if (scheduledForUtc < now.AddMinutes(-1))
            throw Invalid(nameof(request.ScheduledForLocal), "That time has already passed.");
        if (scheduledForUtc > now + Publication.MaxScheduleAhead)
            throw Invalid(nameof(request.ScheduledForLocal), "Posts can be scheduled up to 90 days ahead.");

        var platforms = (request.PublishToFacebook ? PublishPlatforms.Facebook : PublishPlatforms.None)
                        | (request.PublishToInstagram ? PublishPlatforms.Instagram : PublishPlatforms.None);
        var publication = Publication.Schedule(
            agencyId, post.Id, account.Id, platforms, post.ComposeCaption(request.CaptionOverride),
            request.CreateAd, request.DailyBudget, scheduledForUtc, now);

        post.Save(now);
        db.Publications.Add(publication);
        await db.SaveChangesAsync(cancellationToken);

        // "Now" goes out immediately; future ones are picked up by the scheduler.
        if (publication.IsDue(time.GetUtcNow()))
            await dispatcher.DispatchAsync(publication);

        return PostReader.ToDto(publication, account.PageName);
    }

    private static ValidationException Invalid(string property, string message) => new([new ValidationFailure(property, message)]);
}
