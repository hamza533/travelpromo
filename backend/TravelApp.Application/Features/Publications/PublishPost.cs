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
    DateTime? ScheduledForLocal,
    // Null = follow Settings → WhatsApp (chat link added when chat links are on).
    bool? IncludeWhatsAppLink = null,
    // Paid ads only: what the ad is for (default Reach) and its markets (default: the agency's country).
    AdGoal? AdGoal = null,
    IReadOnlyList<string>? AdCountries = null) : IRequest<PublicationDto>;

internal sealed class PublishPostValidator : AbstractValidator<PublishPostCommand>
{
    public PublishPostValidator()
    {
        RuleFor(x => x.PostId).NotEmpty();
        RuleFor(x => x.MetaAccountId).NotEmpty();
        RuleFor(x => x.CaptionOverride).MaximumLength(2200);
        RuleFor(x => x.AdGoal).IsInEnum().When(x => x.AdGoal is not null).WithMessage("Choose what the ad should do.");
        RuleFor(x => x.AdCountries).Must(c => c is null || c.Count <= 25).WithMessage("An ad can target at most 25 countries.");
        RuleForEach(x => x.AdCountries).Matches("^[A-Za-z]{2}$").WithMessage("Choose the ad's countries from the list.");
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
    WhatsApp.WhatsAppLinks whatsAppLinks,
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
        // Connected tools: never paid ads; publishing right away needs a key the Owner allowed to publish.
        if (currentUser.IsAccessKey)
        {
            if (request.CreateAd)
                throw Invalid(nameof(request.CreateAd), "Connected tools can't create paid ads. Do that in the TravelPromo app.");
            if (request.ScheduledForLocal is null && !currentUser.KeyScopes.HasFlag(Domain.AccessKeys.AccessScopes.Publish))
                throw Invalid(nameof(request.ScheduledForLocal), "This access key may schedule posts but not publish them right away.");
        }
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
        // Captions are composed per platform now, so what was previewed is what gets posted.
        var caption = post.ComposeCaption(request.CaptionOverride);
        string? instagramCaption = null;
        if (request.IncludeWhatsAppLink != false && post.Format != PostFormat.Story)
        {
            var (link, _) = await whatsAppLinks.ForPostAsync(agencyId, post.Id, cancellationToken);
            if (link is not null)
            {
                caption = post.ComposeCaption(request.CaptionOverride, link.FacebookLine);
                instagramCaption = post.ComposeCaption(request.CaptionOverride, link.InstagramLine);
            }
        }
        // Paid ad: its goal and markets. Chat ads need the feature on and a usable WhatsApp number,
        // and their text drops the chat-link line (the ad's button opens WhatsApp).
        var adGoal = request.CreateAd ? request.AdGoal ?? AdGoal.Reach : AdGoal.Reach;
        string? adCaption = null;
        if (adGoal == AdGoal.WhatsAppChats)
        {
            var chatAdsOn = await db.AgencyWhatsAppSettings.AsNoTracking()
                .AnyAsync(s => s.AgencyId == agencyId && s.ClickToChatAdsEnabled, cancellationToken);
            if (!chatAdsOn)
                throw Invalid(nameof(request.AdGoal), "WhatsApp chat ads are switched off. Turn them on in Settings → WhatsApp.");
            var (chatLink, reason) = await whatsAppLinks.ForPostAsync(agencyId, post.Id, cancellationToken, requireLinksOn: false);
            if (chatLink is null) throw Invalid(nameof(request.AdGoal), reason!);
            adCaption = post.ComposeCaption(request.CaptionOverride);
        }
        var adCountries = request.AdCountries is { Count: > 0 } chosen
            ? chosen
            : [await db.Agencies.AsNoTracking().Where(a => a.Id == agencyId).Select(a => a.CountryCode).SingleAsync(cancellationToken) ?? "US"];

        var publication = Publication.Schedule(
            agencyId, post.Id, account.Id, platforms, caption,
            request.CreateAd, request.DailyBudget, scheduledForUtc, now, instagramCaption,
            adGoal, request.CreateAd ? adCountries : null, adCaption);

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
