using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.AccessKeys;
using TravelApp.Domain.Users;

namespace TravelApp.Application.Features.AccessKeys;

/// <summary>Where connected tools reach the API (section "ConnectedTools").</summary>
public sealed class ConnectedToolsOptions
{
    public const string SectionName = "ConnectedTools";
    /// <summary>The address tools call, e.g. https://api.example.com (no /api suffix).</summary>
    public string ApiUrl { get; init; } = "http://localhost:5000";
}

public sealed record AccessKeyDto(
    Guid Id,
    string Name,
    string Prefix,
    string OwnerName,
    bool IsYours,
    bool CanCreateDrafts,
    bool CanSchedule,
    bool CanPublish,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? RevokedAt,
    bool Active);

/// <summary>Keys the caller can see (their own; the Owner sees everyone's), what they may give a new key, and the address tools use.</summary>
public sealed record AccessKeysDto(IReadOnlyList<AccessKeyDto> Keys, bool CanCreateDrafts, bool CanSchedule, bool CanPublish, string ApiUrl);

/// <summary>The new key and the only copy of its secret.</summary>
public sealed record CreatedAccessKeyDto(AccessKeyDto Key, string Secret);

public sealed record AccessKeyActivityDto(Guid Id, string KeyName, string Action, Guid? TargetId, int StatusCode, DateTimeOffset At);

internal static class AccessKeyQueries
{
    public static async Task<(TeamRole Role, string Name)> MemberAsync(IApplicationDbContext db, ICurrentUser user, CancellationToken ct) =>
        await db.AgencyUsers.AsNoTracking()
            .Where(u => u.Id == user.UserId && u.AgencyId == user.AgencyId && u.RemovedAt == null)
            .Select(u => new ValueTuple<TeamRole, string>(u.Role, u.FullName))
            .SingleOrDefaultAsync(ct) is var (role, name) && name is not null
            ? (role, name)
            : throw new ForbiddenException("You're no longer a member of this team.");

    public static AccessKeyDto ToDto(AccessKey k, string ownerName, Guid currentUserId, DateTimeOffset now) => new(
        k.Id, k.Name, k.Prefix, ownerName, k.UserId == currentUserId,
        k.Scopes.HasFlag(AccessScopes.Drafts), k.Scopes.HasFlag(AccessScopes.Schedule), k.Scopes.HasFlag(AccessScopes.Publish),
        k.CreatedAt, k.ExpiresAt, k.LastUsedAt, k.RevokedAt, k.IsActive(now));
}

// ── List ─────────────────────────────────────────────────────────────────────

public sealed record ListAccessKeysQuery : IRequest<AccessKeysDto>;

internal sealed class ListAccessKeysHandler(IApplicationDbContext db, ICurrentUser currentUser, IOptions<ConnectedToolsOptions> options, TimeProvider time)
    : IRequestHandler<ListAccessKeysQuery, AccessKeysDto>
{
    public async Task<AccessKeysDto> Handle(ListAccessKeysQuery request, CancellationToken cancellationToken)
    {
        var (role, _) = await AccessKeyQueries.MemberAsync(db, currentUser, cancellationToken);
        var query = db.AccessKeys.AsNoTracking().Where(k => k.AgencyId == currentUser.AgencyId);
        if (role != TeamRole.Owner) query = query.Where(k => k.UserId == currentUser.UserId);
        var rows = await query
            .Join(db.AgencyUsers.AsNoTracking(), k => k.UserId, u => u.Id, (k, u) => new { Key = k, u.FullName })
            .OrderBy(x => x.Key.RevokedAt != null).ThenByDescending(x => x.Key.CreatedAt).Take(200)
            .ToListAsync(cancellationToken);
        var allowed = AccessKey.AllowedFor(role);
        var now = time.GetUtcNow();
        return new AccessKeysDto(
            [.. rows.Select(r => AccessKeyQueries.ToDto(r.Key, r.FullName, currentUser.UserId, now))],
            allowed.HasFlag(AccessScopes.Drafts), allowed.HasFlag(AccessScopes.Schedule), allowed.HasFlag(AccessScopes.Publish),
            options.Value.ApiUrl.TrimEnd('/'));
    }
}

// ── Create ───────────────────────────────────────────────────────────────────

public sealed record CreateAccessKeyCommand(string Name, bool CreateDrafts, bool Schedule, bool Publish, int? ExpiresInDays = null) : IRequest<CreatedAccessKeyDto>;

internal sealed class CreateAccessKeyValidator : AbstractValidator<CreateAccessKeyCommand>
{
    public CreateAccessKeyValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Give the key a name, e.g. \"Claude on my laptop\".").MaximumLength(AccessKey.MaxNameLength);
        RuleFor(x => x.ExpiresInDays).InclusiveBetween(1, 365).When(x => x.ExpiresInDays is not null).WithMessage("Choose 1 to 365 days.");
    }
}

internal sealed class CreateAccessKeyHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<CreateAccessKeyCommand, CreatedAccessKeyDto>
{
    public const int MaxActiveKeysPerPerson = 20;

    public async Task<CreatedAccessKeyDto> Handle(CreateAccessKeyCommand request, CancellationToken cancellationToken)
    {
        var (role, name) = await AccessKeyQueries.MemberAsync(db, currentUser, cancellationToken);
        var now = time.GetUtcNow();
        var active = await db.AccessKeys.CountAsync(k => k.UserId == currentUser.UserId && k.RevokedAt == null
                                                      && (k.ExpiresAt == null || k.ExpiresAt > now), cancellationToken);
        if (active >= MaxActiveKeysPerPerson) throw new ConflictException($"You have {MaxActiveKeysPerPerson} active keys. Revoke one you no longer use first.");

        var scopes = AccessScopes.Read
                     | (request.CreateDrafts ? AccessScopes.Drafts : AccessScopes.None)
                     | (request.Schedule ? AccessScopes.Schedule : AccessScopes.None)
                     | (request.Publish ? AccessScopes.Publish : AccessScopes.None);
        var (key, secret) = AccessKey.Issue(currentUser.AgencyId, currentUser.UserId, role, request.Name, scopes,
            request.ExpiresInDays is { } days ? now.AddDays(days) : null, now);
        db.AccessKeys.Add(key);
        await db.SaveChangesAsync(cancellationToken);
        return new CreatedAccessKeyDto(AccessKeyQueries.ToDto(key, name, currentUser.UserId, now), secret);
    }
}

// ── Revoke ───────────────────────────────────────────────────────────────────

public sealed record RevokeAccessKeyCommand(Guid KeyId) : IRequest;

internal sealed class RevokeAccessKeyHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<RevokeAccessKeyCommand>
{
    public async Task Handle(RevokeAccessKeyCommand request, CancellationToken cancellationToken)
    {
        var (role, _) = await AccessKeyQueries.MemberAsync(db, currentUser, cancellationToken);
        var key = await db.AccessKeys.SingleOrDefaultAsync(k => k.Id == request.KeyId && k.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException("Access key", request.KeyId);
        if (key.UserId != currentUser.UserId && role != TeamRole.Owner)
            throw new ForbiddenException("Only the agency owner can revoke someone else's key.");
        key.Revoke(currentUser.UserId, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }
}

// ── Activity ─────────────────────────────────────────────────────────────────

public sealed record ListAccessKeyActivityQuery : IRequest<IReadOnlyList<AccessKeyActivityDto>>;

internal sealed class ListAccessKeyActivityHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<ListAccessKeyActivityQuery, IReadOnlyList<AccessKeyActivityDto>>
{
    public async Task<IReadOnlyList<AccessKeyActivityDto>> Handle(ListAccessKeyActivityQuery request, CancellationToken cancellationToken)
    {
        var (role, _) = await AccessKeyQueries.MemberAsync(db, currentUser, cancellationToken);
        var query = from a in db.AccessKeyActivities.AsNoTracking()
                    join k in db.AccessKeys.AsNoTracking() on a.AccessKeyId equals k.Id
                    where a.AgencyId == currentUser.AgencyId && (role == TeamRole.Owner || k.UserId == currentUser.UserId)
                    orderby a.At descending
                    select new AccessKeyActivityDto(a.Id, k.Name, a.Action, a.TargetId, a.StatusCode, a.At);
        return await query.Take(100).ToListAsync(cancellationToken);
    }
}

// ── Who is calling (for connected tools) ─────────────────────────────────────

/// <summary>The agency and person a key acts for, and what it may do (capped by their role).</summary>
public sealed record CurrentAccessDto(string AgencyName, string PersonName, TeamRole Role, string? KeyName, bool CanCreateDrafts, bool CanSchedule, bool CanPublish);

public sealed record GetCurrentAccessQuery : IRequest<CurrentAccessDto>;

internal sealed class GetCurrentAccessHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetCurrentAccessQuery, CurrentAccessDto>
{
    public async Task<CurrentAccessDto> Handle(GetCurrentAccessQuery request, CancellationToken cancellationToken)
    {
        var (role, name) = await AccessKeyQueries.MemberAsync(db, currentUser, cancellationToken);
        var agency = await db.Agencies.AsNoTracking().Where(a => a.Id == currentUser.AgencyId).Select(a => a.Name).SingleAsync(cancellationToken);
        var effective = currentUser.KeyScopes & AccessKey.AllowedFor(role);
        return new CurrentAccessDto(agency, name, role, currentUser.AccessKeyName,
            effective.HasFlag(AccessScopes.Drafts), effective.HasFlag(AccessScopes.Schedule), effective.HasFlag(AccessScopes.Publish));
    }
}
