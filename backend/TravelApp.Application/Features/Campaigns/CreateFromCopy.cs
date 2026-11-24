using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;
using TravelApp.Domain.Media;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Tours;

namespace TravelApp.Application.Features.Campaigns;

/// <summary>
/// "The tool writes it": a connected tool (Claude, Cursor, Codex…) sends finished posts for a saved
/// tour (words + which library photos or clips to show). The app lays them out with the brand kit and
/// renders them as drafts in the studio, like a generation round but with no AI copy and no stock
/// footage. Up to three posts per format (they fill the studio's three slots).
/// </summary>
public sealed record CreateFromCopyCommand(
    Guid TourId,
    IReadOnlyList<SuppliedPostInput> Posts,
    // Reel soundtrack: Auto (agency track for each post's mood), Track (MusicTrackId) or None.
    MusicMode MusicMode = MusicMode.Auto,
    Guid? MusicTrackId = null,
    // Shown on the drafts as "From …"; defaults to the access key's name.
    string? ToolName = null) : IRequest<CampaignStatusResponse>;

public sealed record SuppliedPostInput(
    PostFormat Format,
    string Headline,
    string? Caption,
    IReadOnlyList<string>? Hashtags,
    IReadOnlyList<Guid> MediaAssetIds,
    string? CallToAction = null,
    // Reel: short lines shown one per scene.
    IReadOnlyList<string>? ReelLines = null,
    // Image post: up to three selling points.
    IReadOnlyList<string>? Bullets = null,
    // Carousel: the cards in order (cover, highlights, offer).
    IReadOnlyList<SuppliedSlide>? Slides = null,
    // Reel: upbeat, cinematic, chill, epic or romantic.
    string? MusicMood = null);

internal sealed class CreateFromCopyValidator : AbstractValidator<CreateFromCopyCommand>
{
    public CreateFromCopyValidator()
    {
        RuleFor(x => x.TourId).NotEmpty().WithMessage("Choose the tour these posts are for (create it first if needed).");
        RuleFor(x => x.Posts).NotEmpty().Must(p => p.Count <= SuppliedCopy.MaxPosts)
            .WithMessage($"Send 1 to {SuppliedCopy.MaxPosts} posts.");
        RuleForEach(x => x.Posts).ChildRules(p =>
        {
            p.RuleFor(x => x.Format).IsInEnum();
            p.RuleFor(x => x.MediaAssetIds).NotNull();
        });
        RuleFor(x => x.MusicMode).IsInEnum();
        RuleFor(x => x.MusicTrackId).NotNull().When(x => x.MusicMode == MusicMode.Track)
            .WithMessage("Choose a track, or let the music be picked automatically.");
        RuleFor(x => x.ToolName).MaximumLength(60);
    }
}

internal sealed class CreateFromCopyHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    GenerationTrigger generation,
    TimeProvider time) : IRequestHandler<CreateFromCopyCommand, CampaignStatusResponse>
{
    public async Task<CampaignStatusResponse> Handle(CreateFromCopyCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var tour = await db.Tours.AsNoTracking().SingleOrDefaultAsync(t => t.Id == request.TourId && t.AgencyId == agencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Tour), request.TourId);
        var defaultCta = await db.Agencies.AsNoTracking().Where(a => a.Id == agencyId)
            .Select(a => a.Preferences.DefaultCallToAction).SingleAsync(cancellationToken);

        var posts = request.Posts.Select(p => new SuppliedPost(p.Format, VideoConcept.Adventure, p.Headline, p.Caption ?? "",
            p.Hashtags ?? [], p.CallToAction ?? "", p.ReelLines ?? [], p.Bullets ?? [], p.Slides ?? [], p.MediaAssetIds ?? [], p.MusicMood)).ToList();
        List<SuppliedPost> normalized;
        try { normalized = SuppliedCopy.Normalize(posts, defaultCta); }
        catch (DomainException ex) { throw Invalid("posts", ex.Message); }

        await EnsureMediaAsync(agencyId, normalized, cancellationToken);
        if (request.MusicMode == MusicMode.Track
            && !await db.MusicTracks.AnyAsync(t => t.Id == request.MusicTrackId && t.AgencyId == agencyId, cancellationToken))
            throw new NotFoundException(nameof(MusicTrack), request.MusicTrackId!);

        var formats = normalized.Select(p => p.Format).Distinct().ToList();
        await generation.EnsureStorageForRoundAsync(agencyId, formats, cancellationToken);

        var now = time.GetUtcNow();
        var campaign = Campaign.Create(
            agencyId, currentUser.UserId, tour.Title, tour.Destination, tour.DurationDays, tour.PriceFrom, tour.Currency,
            tour.Itinerary, tour.Highlights, tour.TargetAudience, now, tour.Id,
            priceBasis: tour.PriceBasis, musicMode: request.MusicMode, musicTrackId: request.MusicTrackId);
        var toolName = !string.IsNullOrWhiteSpace(request.ToolName) ? request.ToolName : currentUser.AccessKeyName ?? "Connected tool";
        campaign.UseSuppliedCopy(toolName, normalized, defaultCta);
        campaign.StartGeneration(now);

        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(cancellationToken);

        await generation.TriggerAsync(campaign);
        return CampaignStatusResponse.From(campaign);
    }

    /// <summary>Every picked item must be one of the agency's ready photos or clips.</summary>
    private async Task EnsureMediaAsync(Guid agencyId, List<SuppliedPost> posts, CancellationToken cancellationToken)
    {
        var ids = posts.SelectMany(p => p.MediaAssetIds).Distinct().ToList();
        var found = await db.MediaAssets.AsNoTracking()
            .Where(a => a.AgencyId == agencyId && ids.Contains(a.Id))
            .Select(a => new { a.Id, a.Status })
            .ToListAsync(cancellationToken);
        if (ids.FirstOrDefault(id => found.All(a => a.Id != id)) is var missing && missing != Guid.Empty)
            throw new NotFoundException(nameof(MediaAsset), missing);
        if (found.Any(a => a.Status != MediaAssetStatus.Ready))
            throw Invalid("posts", "Some of the chosen photos or clips are still being processed. Wait until they are ready and try again.");
    }

    private static ValidationException Invalid(string property, string message) =>
        new([new FluentValidation.Results.ValidationFailure(property, message)]);
}
