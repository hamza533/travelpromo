using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Features.Posts;
using TravelApp.Domain.Posts;

namespace TravelApp.Application.Features.Publications;

// ── Upcoming / history ────────────────────────────────────────────────────────

public sealed record ListPublicationsQuery(PublicationStatus? Status) : IRequest<IReadOnlyList<PublicationDto>>;

internal sealed class ListPublicationsHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<ListPublicationsQuery, IReadOnlyList<PublicationDto>>
{
    public async Task<IReadOnlyList<PublicationDto>> Handle(ListPublicationsQuery request, CancellationToken cancellationToken)
    {
        var query = db.Publications.AsNoTracking().Where(p => p.AgencyId == currentUser.AgencyId);
        if (request.Status is { } status) query = query.Where(p => p.Status == status);

        var rows = await query
            .OrderByDescending(p => p.ScheduledForUtc)
            .Take(200)
            .Join(db.MetaAccounts, p => p.MetaAccountId, m => m.Id, (p, m) => new { Publication = p, m.PageName })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => PostReader.ToDto(r.Publication, r.PageName))];
    }
}

// ── Cancel / retry ────────────────────────────────────────────────────────────

public sealed record CancelPublicationCommand(Guid PublicationId) : IRequest<PublicationDto>;

public sealed record RetryPublicationCommand(Guid PublicationId) : IRequest<PublicationDto>;

/// <summary>Moves a scheduled publication; the time is wall-clock in the agency's time zone.</summary>
public sealed record ReschedulePublicationCommand(Guid PublicationId, DateTime ScheduledForLocal) : IRequest<PublicationDto>;

internal sealed class PublicationActionsHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    PublicationDispatcher dispatcher,
    TimeProvider time)
    : IRequestHandler<CancelPublicationCommand, PublicationDto>,
      IRequestHandler<RetryPublicationCommand, PublicationDto>,
      IRequestHandler<ReschedulePublicationCommand, PublicationDto>
{
    public async Task<PublicationDto> Handle(ReschedulePublicationCommand request, CancellationToken cancellationToken)
    {
        var publication = await LoadAsync(request.PublicationId, cancellationToken);
        var utc = await AgencyTime.ToUtcAsync(db, currentUser.AgencyId, request.ScheduledForLocal, "scheduledForLocal", cancellationToken);
        publication.Reschedule(utc, time.GetUtcNow());
        // xmin guards the race with the scheduler claiming it at the same moment.
        await db.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(publication, cancellationToken);
    }

    public async Task<PublicationDto> Handle(CancelPublicationCommand request, CancellationToken cancellationToken)
    {
        var publication = await LoadAsync(request.PublicationId, cancellationToken);
        publication.Cancel(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(publication, cancellationToken);
    }

    public async Task<PublicationDto> Handle(RetryPublicationCommand request, CancellationToken cancellationToken)
    {
        var publication = await LoadAsync(request.PublicationId, cancellationToken);
        publication.Retry(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await dispatcher.DispatchAsync(publication);
        return await ToDtoAsync(publication, cancellationToken);
    }

    private async Task<Publication> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Publications.SingleOrDefaultAsync(p => p.Id == id && p.AgencyId == currentUser.AgencyId, cancellationToken)
        ?? throw new NotFoundException(nameof(Publication), id);

    private async Task<PublicationDto> ToDtoAsync(Publication publication, CancellationToken cancellationToken)
    {
        var pageName = await db.MetaAccounts.Where(m => m.Id == publication.MetaAccountId).Select(m => m.PageName).SingleAsync(cancellationToken);
        return PostReader.ToDto(publication, pageName);
    }
}

// ── Scheduler tick (system, not user-scoped) ──────────────────────────────────

/// <summary>Dispatches due publications and fails ones whose workflow never reported back.</summary>
public sealed record ProcessScheduledPublicationsCommand : IRequest<int>;

internal sealed class ProcessScheduledPublicationsHandler(
    IApplicationDbContext db,
    PublicationDispatcher dispatcher,
    TimeProvider time,
    ILogger<ProcessScheduledPublicationsHandler> logger) : IRequestHandler<ProcessScheduledPublicationsCommand, int>
{
    private const int BatchSize = 20;

    public async Task<int> Handle(ProcessScheduledPublicationsCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();

        var due = await db.Publications
            .Where(p => p.Status == PublicationStatus.Scheduled && p.ScheduledForUtc <= now)
            .OrderBy(p => p.ScheduledForUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
        foreach (var publication in due)
            await dispatcher.DispatchAsync(publication);

        var cutoff = now - Publication.ResultTimeout;
        var stale = await db.Publications
            .Where(p => p.Status == PublicationStatus.Publishing && p.DispatchedAt < cutoff)
            .ToListAsync(cancellationToken);
        foreach (var publication in stale)
        {
            logger.LogWarning("Publication {PublicationId} got no result within {Timeout}", publication.Id, Publication.ResultTimeout);
            publication.TimeOut(now);
        }
        if (stale.Count > 0) await db.SaveChangesAsync(cancellationToken);

        return due.Count;
    }
}
