using System.Net;
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Features.Auth;
using TravelApp.Domain.Users;

namespace TravelApp.Application.Features.Team;

public sealed record TeamMemberDto(Guid UserId, string Email, string FullName, TeamRole Role, bool IsYou, DateTimeOffset JoinedAt);

public sealed record InvitationDto(Guid Id, string Email, TeamRole Role, string InvitedBy, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

public sealed record TeamDto(TeamRole YourRole, IReadOnlyList<TeamMemberDto> Members, IReadOnlyList<InvitationDto> Invitations);

/// <summary>An invitation plus its one-time link, shown once to the owner who created it.</summary>
public sealed record CreatedInvitationDto(InvitationDto Invitation, string InviteUrl, bool EmailSent);

internal static class InviteTokens
{
    /// <summary>256 random bits, URL-safe.</summary>
    public static string Create() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

internal static class TeamGuards
{
    /// <summary>An agency must always keep at least one active Owner.</summary>
    public static async Task EnsureAnotherOwnerAsync(IApplicationDbContext db, User member, CancellationToken cancellationToken)
    {
        if (member.Role != TeamRole.Owner) return;
        var owners = await db.AgencyUsers.CountAsync(u => u.AgencyId == member.AgencyId && u.Role == TeamRole.Owner && u.RemovedAt == null, cancellationToken);
        if (owners <= 1) throw new ConflictException("Your agency needs at least one owner. Make someone else an owner first.");
    }

    public static async Task<User> LoadMemberAsync(IApplicationDbContext db, Guid agencyId, Guid userId, CancellationToken cancellationToken) =>
        await db.AgencyUsers.SingleOrDefaultAsync(u => u.Id == userId && u.AgencyId == agencyId && u.RemovedAt == null, cancellationToken)
        ?? throw new NotFoundException(nameof(User), userId);
}

// ── Read ──────────────────────────────────────────────────────────────────────

public sealed record GetTeamQuery : IRequest<TeamDto>;

internal sealed class GetTeamHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<GetTeamQuery, TeamDto>
{
    public async Task<TeamDto> Handle(GetTeamQuery request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var members = await db.AgencyUsers.AsNoTracking()
            .Where(u => u.AgencyId == agencyId && u.RemovedAt == null)
            .OrderBy(u => u.Role).ThenBy(u => u.FullName)
            .ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        var invitations = await db.Invitations.AsNoTracking()
            .Where(i => i.AgencyId == agencyId && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now)
            .OrderByDescending(i => i.CreatedAt)
            .Join(db.AgencyUsers, i => i.InvitedByUserId, u => u.Id, (i, u) => new InvitationDto(i.Id, i.Email, i.Role, u.FullName, i.CreatedAt, i.ExpiresAt))
            .ToListAsync(cancellationToken);

        var you = members.Single(m => m.Id == currentUser.UserId);
        return new TeamDto(
            you.Role,
            [.. members.Select(m => new TeamMemberDto(m.Id, m.Email, m.FullName, m.Role, m.Id == you.Id, m.CreatedAt))],
            invitations);
    }
}

// ── Invite ────────────────────────────────────────────────────────────────────

public sealed record InviteMemberCommand(string Email, TeamRole Role) : IRequest<CreatedInvitationDto>;

internal sealed class InviteMemberValidator : AbstractValidator<InviteMemberCommand>
{
    public InviteMemberValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Role).IsInEnum();
    }
}

internal sealed class InviteMemberHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IEmailSender email,
    IOptions<AppLinksOptions> links,
    TimeProvider time,
    ILogger<InviteMemberHandler> logger) : IRequestHandler<InviteMemberCommand, CreatedInvitationDto>
{
    public async Task<CreatedInvitationDto> Handle(InviteMemberCommand request, CancellationToken cancellationToken)
    {
        var agencyId = currentUser.AgencyId;
        var address = request.Email.Trim().ToLowerInvariant();

        // One account per email across the product; a removed member of this agency can rejoin.
        var existing = await db.AgencyUsers.AsNoTracking().SingleOrDefaultAsync(u => u.Email == address, cancellationToken);
        if (existing is not null && (existing.AgencyId != agencyId || existing.IsActive))
            throw new ValidationException([new ValidationFailure(nameof(request.Email),
                existing.AgencyId == agencyId ? "This person is already on your team." : "This email already has a TravelPromo account with another agency.")]);

        var now = time.GetUtcNow();
        // A new invitation replaces any pending one for the same address.
        var pending = await db.Invitations
            .Where(i => i.AgencyId == agencyId && i.Email == address && i.AcceptedAt == null && i.RevokedAt == null)
            .ToListAsync(cancellationToken);
        pending.ForEach(i => i.Revoke(now));

        var token = InviteTokens.Create();
        var invitation = Invitation.Create(agencyId, address, request.Role, InviteTokens.Hash(token), currentUser.UserId, now);
        db.Invitations.Add(invitation);
        await db.SaveChangesAsync(cancellationToken);

        var inviter = await db.AgencyUsers.AsNoTracking().Where(u => u.Id == currentUser.UserId).Select(u => u.FullName).SingleAsync(cancellationToken);
        var agencyName = await db.Agencies.AsNoTracking().Where(a => a.Id == agencyId).Select(a => a.Name).SingleAsync(cancellationToken);
        var url = links.Value.Frontend($"/invite/{token}");

        var sent = true;
        try
        {
            var safeAgency = WebUtility.HtmlEncode(agencyName);
            var safeInviter = WebUtility.HtmlEncode(inviter);
            await email.SendAsync(
                address,
                $"{inviter} invited you to {agencyName} on TravelPromo",
                $"""
                <p>{safeInviter} invited you to join <strong>{safeAgency}</strong> on TravelPromo as <strong>{request.Role}</strong>.</p>
                <p><a href="{url}">Accept the invitation</a> (valid for 7 days).</p>
                <p>If you weren't expecting this, you can ignore this email.</p>
                """,
                $"{inviter} invited you to join {agencyName} on TravelPromo as {request.Role}.\n\nAccept: {url}\n\nThe link is valid for 7 days.",
                cancellationToken);
        }
        catch (Exception ex)
        {
            // The owner still gets the link to share another way.
            sent = false;
            logger.LogWarning(ex, "Couldn't email the invitation to {Email}", address);
        }

        return new CreatedInvitationDto(
            new InvitationDto(invitation.Id, invitation.Email, invitation.Role, inviter, invitation.CreatedAt, invitation.ExpiresAt), url, sent);
    }
}

public sealed record RevokeInvitationCommand(Guid InvitationId) : IRequest;

internal sealed class RevokeInvitationHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<RevokeInvitationCommand>
{
    public async Task Handle(RevokeInvitationCommand request, CancellationToken cancellationToken)
    {
        var invitation = await db.Invitations.SingleOrDefaultAsync(i => i.Id == request.InvitationId && i.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(Invitation), request.InvitationId);
        invitation.Revoke(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }
}

// ── Roles / removal ───────────────────────────────────────────────────────────

public sealed record ChangeMemberRoleCommand(Guid UserId, TeamRole Role) : IRequest;

internal sealed class ChangeMemberRoleValidator : AbstractValidator<ChangeMemberRoleCommand>
{
    public ChangeMemberRoleValidator() => RuleFor(x => x.Role).IsInEnum();
}

internal sealed class ChangeMemberRoleHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<ChangeMemberRoleCommand>
{
    public async Task Handle(ChangeMemberRoleCommand request, CancellationToken cancellationToken)
    {
        var member = await TeamGuards.LoadMemberAsync(db, currentUser.AgencyId, request.UserId, cancellationToken);
        if (member.Role == request.Role) return;
        if (request.Role != TeamRole.Owner) await TeamGuards.EnsureAnotherOwnerAsync(db, member, cancellationToken);
        member.ChangeRole(request.Role);
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Removes a member: they lose access immediately; their campaigns and posts stay.</summary>
public sealed record RemoveMemberCommand(Guid UserId) : IRequest;

internal sealed class RemoveMemberHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<RemoveMemberCommand>
{
    public async Task Handle(RemoveMemberCommand request, CancellationToken cancellationToken)
    {
        var member = await TeamGuards.LoadMemberAsync(db, currentUser.AgencyId, request.UserId, cancellationToken);
        await TeamGuards.EnsureAnotherOwnerAsync(db, member, cancellationToken);
        member.Remove(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }
}

// ── Public: view and accept an invitation ─────────────────────────────────────

public sealed record InvitationPreviewDto(string AgencyName, string Email, TeamRole Role, string InvitedBy, DateTimeOffset ExpiresAt, bool IsValid, string? Problem);

public sealed record GetInvitationQuery(string Token) : IRequest<InvitationPreviewDto>;

internal sealed class GetInvitationHandler(IApplicationDbContext db, TimeProvider time) : IRequestHandler<GetInvitationQuery, InvitationPreviewDto>
{
    public async Task<InvitationPreviewDto> Handle(GetInvitationQuery request, CancellationToken cancellationToken)
    {
        var hash = InviteTokens.Hash(request.Token ?? string.Empty);
        var row = await db.Invitations.AsNoTracking()
            .Where(i => i.TokenHash == hash)
            .Join(db.Agencies, i => i.AgencyId, a => a.Id, (i, a) => new { Invitation = i, AgencyName = a.Name })
            .Join(db.AgencyUsers, x => x.Invitation.InvitedByUserId, u => u.Id, (x, u) => new { x.Invitation, x.AgencyName, InvitedBy = u.FullName })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Invitation), "link");

        var i = row.Invitation;
        var now = time.GetUtcNow();
        var problem = i.AcceptedAt is not null ? "This invitation was already used. Sign in instead."
            : i.RevokedAt is not null ? "This invitation was withdrawn."
            : i.ExpiresAt <= now ? "This invitation has expired. Ask for a new one."
            : null;
        return new InvitationPreviewDto(row.AgencyName, i.Email, i.Role, row.InvitedBy, i.ExpiresAt, problem is null, problem);
    }
}

public sealed record AcceptInvitationCommand(string Token, string FullName, string Password) : IRequest<AuthResponse>;

internal sealed class AcceptInvitationValidator : AbstractValidator<AcceptInvitationCommand>
{
    public AcceptInvitationValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(100);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
    }
}

internal sealed class AcceptInvitationHandler(IApplicationDbContext db, IIdentityService identity, IJwtTokenService tokens, TimeProvider time)
    : IRequestHandler<AcceptInvitationCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(AcceptInvitationCommand request, CancellationToken cancellationToken)
    {
        var hash = InviteTokens.Hash(request.Token);
        var invitation = await db.Invitations.SingleOrDefaultAsync(i => i.TokenHash == hash, cancellationToken)
            ?? throw new NotFoundException(nameof(Invitation), "link");
        var now = time.GetUtcNow();
        invitation.Accept(now); // throws a clear message when used, withdrawn or expired

        var existing = await db.AgencyUsers.SingleOrDefaultAsync(u => u.Email == invitation.Email, cancellationToken);
        User user;
        IReadOnlyList<IdentityFailure> failures;
        if (existing is null)
        {
            user = User.Create(invitation.AgencyId, invitation.Email, request.FullName, now, invitation.Role);
            db.AgencyUsers.Add(user);
            failures = await identity.CreateUserAsync(user.Id, user.Email, request.Password, cancellationToken); // saves everything
        }
        else if (existing.AgencyId == invitation.AgencyId && !existing.IsActive)
        {
            user = existing;
            user.Reactivate(request.FullName, invitation.Role);
            failures = await identity.SetPasswordAsync(user.Id, request.Password, cancellationToken);
            if (failures.Count == 0) await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            throw new ConflictException("This email already has an account. Sign in instead.");
        }

        if (failures.Count > 0)
            throw new ValidationException(failures.Select(f => new ValidationFailure(nameof(request.Password), f.Description)));

        return AuthResponse.Issue(user, tokens);
    }
}
