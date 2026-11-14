using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Features.Tours;
using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Samples;
using TravelApp.Domain.Tours;

namespace TravelApp.Application.Features.Campaigns;

/// <summary>
/// Saves the brief, moves it to Generating and triggers the n8n generation workflow.
/// The tour details are always sent (prefilled from a saved tour when <see cref="TourId"/> is set)
/// and copied into the campaign. Without a TourId, <see cref="SaveAsTour"/> adds them to the catalog.
/// </summary>
public sealed record CreateCampaignCommand(
    string Title,
    string Destination,
    int DurationDays,
    decimal PriceFrom,
    string Currency,
    string Itinerary,
    IReadOnlyList<string>? Highlights,
    string? TargetAudience,
    Guid? TourId = null,
    bool SaveAsTour = true,
    SourcingMode SourcingMode = SourcingMode.StockOnly,
    IReadOnlyList<Guid>? PinnedMediaAssetIds = null,
    // Empty/null means Reel only.
    IReadOnlyList<PostFormat>? Formats = null,
    PriceBasis? PriceBasis = null,
    // Reel soundtrack: Auto (default) matches each idea's mood; Track needs MusicTrackId.
    MusicMode MusicMode = MusicMode.Auto,
    Guid? MusicTrackId = null,
    // Sample posts uploaded for this campaign (one per format); other formats use the agency's.
    IReadOnlyList<Guid>? SampleIds = null,
    // What the Reels are made from; and the media-library folder to draw from (null = whole library).
    ReelStyle ReelStyle = ReelStyle.Videos,
    Guid? SourceFolderId = null) : IRequest<CampaignStatusResponse>, ITourDetails;

internal sealed class CreateCampaignValidator : AbstractValidator<CreateCampaignCommand>
{
    public CreateCampaignValidator()
    {
        TourRules.Apply(this);
        RuleFor(x => x.SourcingMode).IsInEnum();
        RuleFor(x => x.PinnedMediaAssetIds).Must(p => p is null || p.Count <= 60).WithMessage("Pick at most 60 photos or clips.");
        RuleForEach(x => x.Formats).IsInEnum();
        RuleFor(x => x.MusicMode).IsInEnum();
        RuleFor(x => x.ReelStyle).IsInEnum();
        RuleFor(x => x.SampleIds).Must(s => s is null || s.Count <= 4).WithMessage("Use at most one sample per format.");
        RuleFor(x => x.MusicTrackId).NotNull().When(x => x.MusicMode == MusicMode.Track)
            .WithMessage("Choose a track, or let the music be picked automatically.");
    }
}

internal sealed class CreateCampaignHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    GenerationTrigger generation,
    TimeProvider time) : IRequestHandler<CreateCampaignCommand, CampaignStatusResponse>
{
    public async Task<CampaignStatusResponse> Handle(CreateCampaignCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var formats = request.Formats is { Count: > 0 } f ? f : [PostFormat.Reel];
        await generation.EnsureStorageForRoundAsync(agencyId, formats, cancellationToken);
        var pinned = request.PinnedMediaAssetIds ?? [];
        await generation.EnsureSourcingAsync(agencyId, request.SourcingMode, pinned, cancellationToken, request.SourceFolderId);
        await generation.EnsureReelPhotosAsync(agencyId, request.SourcingMode, request.ReelStyle, formats, pinned, request.SourceFolderId, cancellationToken);

        if (request.MusicMode == MusicMode.Track
            && !await db.MusicTracks.AnyAsync(t => t.Id == request.MusicTrackId && t.AgencyId == agencyId, cancellationToken))
            throw new NotFoundException(nameof(TravelApp.Domain.Media.MusicTrack), request.MusicTrackId!);

        var samples = await LoadCampaignSamplesAsync(agencyId, request.SampleIds, cancellationToken);
        if (request.SourceFolderId is { } folderId
            && !await db.Folders.AnyAsync(f => f.Id == folderId && f.AgencyId == agencyId && f.Section == TravelApp.Domain.Folders.FolderSection.Media, cancellationToken))
            throw new NotFoundException("Folder", folderId);

        var now = time.GetUtcNow();
        Guid? tourId = request.TourId;
        if (tourId is { } id)
        {
            if (!await db.Tours.AnyAsync(t => t.Id == id && t.AgencyId == agencyId, cancellationToken))
                throw new NotFoundException(nameof(Tour), id);
        }
        else if (request.SaveAsTour)
        {
            var tour = Tour.Create(agencyId, request.Title, request.Destination, request.DurationDays, request.PriceFrom,
                request.Currency, request.Itinerary, request.Highlights ?? [], request.TargetAudience, now, request.PriceBasis ?? PriceBasis.PerPerson);
            db.Tours.Add(tour);
            tourId = tour.Id;
        }

        var campaign = Campaign.Create(
            agencyId,
            currentUser.UserId,
            request.Title,
            request.Destination,
            request.DurationDays,
            request.PriceFrom,
            request.Currency,
            request.Itinerary,
            request.Highlights ?? [],
            request.TargetAudience,
            now,
            tourId,
            request.SourcingMode,
            pinned,
            formats,
            request.PriceBasis ?? PriceBasis.PerPerson,
            request.MusicMode,
            request.MusicTrackId,
            samples.Select(s => s.Id),
            request.ReelStyle,
            request.SourceFolderId);
        foreach (var sample in samples) sample.AttachTo(campaign.Id, now);
        campaign.StartGeneration(now);
        await generation.ReserveAiClipsAsync(campaign, cancellationToken);

        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(cancellationToken);

        await generation.TriggerAsync(campaign);
        return CampaignStatusResponse.From(campaign);
    }

    /// <summary>The builder's uploads: this agency's campaign samples not used by another campaign, one per format.</summary>
    private async Task<List<SamplePost>> LoadCampaignSamplesAsync(Guid agencyId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken)
    {
        if (ids is not { Count: > 0 }) return [];
        var distinct = ids.Distinct().ToList();
        var samples = await db.SamplePosts
            .Where(s => distinct.Contains(s.Id) && s.AgencyId == agencyId && s.Scope == SampleScope.Campaign && s.CampaignId == null)
            .ToListAsync(cancellationToken);
        if (samples.Count != distinct.Count) throw new NotFoundException(nameof(SamplePost), distinct.First(id => samples.All(s => s.Id != id)));
        if (samples.GroupBy(s => s.Format).Any(g => g.Count() > 1))
            throw new ValidationException([new FluentValidation.Results.ValidationFailure("sampleIds", "Use at most one sample per format.")]);
        return samples;
    }
}
