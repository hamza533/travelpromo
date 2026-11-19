using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Tours;

namespace TravelApp.Application.Features.Tours;

public sealed record TourDto(
    Guid Id,
    string Title,
    string Destination,
    int DurationDays,
    decimal PriceFrom,
    string Currency,
    PriceBasis PriceBasis,
    string Itinerary,
    IReadOnlyList<string> Highlights,
    string? TargetAudience,
    int CampaignCount,
    DateTimeOffset? LastCampaignAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid? FolderId = null,
    string? RefCode = null,
    IReadOnlyList<string>? Inclusions = null,
    IReadOnlyList<string>? Exclusions = null,
    string? Departures = null,
    string? AssistantNotes = null);

/// <summary>The tour fields shared by create/update (and by campaigns started without a saved tour).</summary>
public interface ITourDetails
{
    string Title { get; }
    string Destination { get; }
    int DurationDays { get; }
    decimal PriceFrom { get; }
    string Currency { get; }
    /// <summary>Null = not sent: new tours are per person, edits keep the saved basis.</summary>
    PriceBasis? PriceBasis { get; }
    string Itinerary { get; }
    IReadOnlyList<string>? Highlights { get; }
    string? TargetAudience { get; }
}

internal static class TourRules
{
    public static void Apply<T>(AbstractValidator<T> v) where T : ITourDetails
    {
        v.RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        v.RuleFor(x => x.Destination).NotEmpty().MaximumLength(200);
        v.RuleFor(x => x.DurationDays).InclusiveBetween(1, 60);
        v.RuleFor(x => x.PriceFrom).GreaterThan(0).PrecisionScale(12, 2, ignoreTrailingZeros: true);
        v.RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Za-z]{3}$").WithMessage("Use an ISO 4217 code, e.g. USD.");
        v.RuleFor(x => x.PriceBasis).IsInEnum().WithMessage("Choose whether the price is per person or for the whole package.");
        v.RuleFor(x => x.Itinerary).NotEmpty().MaximumLength(20_000);
        v.RuleFor(x => x.Highlights).Must(h => h is null || h.Count <= 10).WithMessage("At most 10 highlights.");
        v.RuleForEach(x => x.Highlights).NotEmpty().MaximumLength(200);
        v.RuleFor(x => x.TargetAudience).MaximumLength(500);
    }
}

internal static class TourQueries
{
    public static async Task<List<TourDto>> ToDtosAsync(IApplicationDbContext db, IQueryable<Tour> tours, CancellationToken cancellationToken)
    {
        var rows = await tours
            .Select(t => new
            {
                Tour = t,
                Count = db.Campaigns.Count(c => c.TourId == t.Id),
                Last = db.Campaigns.Where(c => c.TourId == t.Id).Max(c => (DateTimeOffset?)c.CreatedAt),
            })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => ToDto(r.Tour, r.Count, r.Last))];
    }

    public static TourDto ToDto(Tour t, int campaignCount, DateTimeOffset? lastCampaignAt) => new(
        t.Id, t.Title, t.Destination, t.DurationDays, t.PriceFrom, t.Currency, t.PriceBasis, t.Itinerary, t.Highlights, t.TargetAudience,
        campaignCount, lastCampaignAt, t.CreatedAt, t.UpdatedAt, t.FolderId, t.RefCode, t.Inclusions, t.Exclusions, t.Departures, t.AssistantNotes);
}

// ── Queries ───────────────────────────────────────────────────────────────────

public sealed record ListToursQuery(string? Search, Folders.FolderFilter? Folder = null) : IRequest<IReadOnlyList<TourDto>>;

internal sealed class ListToursHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<ListToursQuery, IReadOnlyList<TourDto>>
{
    public async Task<IReadOnlyList<TourDto>> Handle(ListToursQuery request, CancellationToken cancellationToken)
    {
        var query = db.Tours.AsNoTracking().Where(t => t.AgencyId == currentUser.AgencyId);
        if (request.Folder is { } folder)
            query = folder.Unfiled ? query.Where(t => t.FolderId == null) : query.Where(t => t.FolderId == folder.FolderId);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(t => t.Title.ToLower().Contains(term) || t.Destination.ToLower().Contains(term));
        }
        return await TourQueries.ToDtosAsync(db, query.OrderByDescending(t => t.UpdatedAt).Take(200), cancellationToken);
    }
}

public sealed record GetTourQuery(Guid TourId) : IRequest<TourDto>;

internal sealed class GetTourHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetTourQuery, TourDto>
{
    public async Task<TourDto> Handle(GetTourQuery request, CancellationToken cancellationToken)
    {
        var query = db.Tours.AsNoTracking().Where(t => t.Id == request.TourId && t.AgencyId == currentUser.AgencyId);
        return (await TourQueries.ToDtosAsync(db, query, cancellationToken)).SingleOrDefault()
            ?? throw new NotFoundException(nameof(Tour), request.TourId);
    }
}

// ── Commands ──────────────────────────────────────────────────────────────────

public sealed record CreateTourCommand(
    string Title, string Destination, int DurationDays, decimal PriceFrom, string Currency, string Itinerary,
    IReadOnlyList<string>? Highlights, string? TargetAudience, PriceBasis? PriceBasis = null,
    // For the WhatsApp assistant; null = not sent (an update keeps what was saved).
    IReadOnlyList<string>? Inclusions = null, IReadOnlyList<string>? Exclusions = null, string? Departures = null, string? AssistantNotes = null)
    : IRequest<TourDto>, ITourDetails;

internal sealed class CreateTourValidator : AbstractValidator<CreateTourCommand>
{
    public CreateTourValidator() => TourRules.Apply(this);
}

internal sealed class CreateTourHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<CreateTourCommand, TourDto>
{
    public async Task<TourDto> Handle(CreateTourCommand r, CancellationToken cancellationToken)
    {
        var tour = Tour.Create(currentUser.AgencyId, r.Title, r.Destination, r.DurationDays, r.PriceFrom, r.Currency, r.Itinerary,
            r.Highlights ?? [], r.TargetAudience, time.GetUtcNow(), r.PriceBasis ?? PriceBasis.PerPerson);
        tour.UpdateAssistantDetails(r.Inclusions, r.Exclusions, r.Departures, r.AssistantNotes, time.GetUtcNow());
        db.Tours.Add(tour);
        await db.SaveChangesAsync(cancellationToken);
        return TourQueries.ToDto(tour, 0, null);
    }
}

public sealed record UpdateTourCommand(
    Guid TourId, string Title, string Destination, int DurationDays, decimal PriceFrom, string Currency, string Itinerary,
    IReadOnlyList<string>? Highlights, string? TargetAudience, PriceBasis? PriceBasis = null,
    // For the WhatsApp assistant; null = not sent (an update keeps what was saved).
    IReadOnlyList<string>? Inclusions = null, IReadOnlyList<string>? Exclusions = null, string? Departures = null, string? AssistantNotes = null)
    : IRequest<TourDto>, ITourDetails;

internal sealed class UpdateTourValidator : AbstractValidator<UpdateTourCommand>
{
    public UpdateTourValidator() => TourRules.Apply(this);
}

internal sealed class UpdateTourHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time, ISender sender)
    : IRequestHandler<UpdateTourCommand, TourDto>
{
    public async Task<TourDto> Handle(UpdateTourCommand r, CancellationToken cancellationToken)
    {
        var tour = await db.Tours.SingleOrDefaultAsync(t => t.Id == r.TourId && t.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Tour), r.TourId);
        // Campaigns keep their own copy of the details, so existing drafts are unaffected.
        tour.Update(r.Title, r.Destination, r.DurationDays, r.PriceFrom, r.Currency, r.Itinerary, r.Highlights ?? [], r.TargetAudience, time.GetUtcNow(), r.PriceBasis ?? tour.PriceBasis);
        if (r.Inclusions is not null || r.Exclusions is not null || r.Departures is not null || r.AssistantNotes is not null)
            tour.UpdateAssistantDetails(r.Inclusions ?? tour.Inclusions, r.Exclusions ?? tour.Exclusions, r.Departures ?? tour.Departures, r.AssistantNotes ?? tour.AssistantNotes, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await sender.Send(new GetTourQuery(tour.Id), cancellationToken);
    }
}

/// <summary>Removes a tour from the catalog. Its campaigns and posts stay (they keep their own copy).</summary>
public sealed record DeleteTourCommand(Guid TourId) : IRequest;

internal sealed class DeleteTourHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<DeleteTourCommand>
{
    public async Task Handle(DeleteTourCommand request, CancellationToken cancellationToken)
    {
        var tour = await db.Tours.SingleOrDefaultAsync(t => t.Id == request.TourId && t.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Tour), request.TourId);
        db.Tours.Remove(tour); // FK sets Campaigns.TourId to null
        await db.SaveChangesAsync(cancellationToken);
    }
}
