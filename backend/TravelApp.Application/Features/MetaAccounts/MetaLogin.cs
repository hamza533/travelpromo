using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.MetaAccounts;

namespace TravelApp.Application.Features.MetaAccounts;

// Facebook Login flow:
//   1. StartMetaLogin  → Facebook's consent dialog URL (state is signed and bound to this user).
//   2. Facebook redirects the browser to the web app's /api/meta/oauth/callback, which calls
//      CompleteMetaLogin with the code: the API exchanges it for a long-lived user token and lists
//      the Pages / Instagram accounts / ad accounts it can manage (held in a 30-minute session).
//   3. The user picks Pages → FinishMetaConnect stores them as MetaAccounts (token encrypted).

internal static class MetaLoginLinks
{
    public const string CallbackPath = "/api/meta/oauth/callback";
    public static string RedirectUri(AppLinksOptions links) => links.Frontend(CallbackPath);
}

public sealed record MetaLoginStatusDto(bool Available, string RedirectUri);

public sealed record GetMetaLoginStatusQuery : IRequest<MetaLoginStatusDto>;

internal sealed class GetMetaLoginStatusHandler(IMetaGraphClient graph, IOptions<AppLinksOptions> links) : IRequestHandler<GetMetaLoginStatusQuery, MetaLoginStatusDto>
{
    public Task<MetaLoginStatusDto> Handle(GetMetaLoginStatusQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new MetaLoginStatusDto(graph.IsConfigured, MetaLoginLinks.RedirectUri(links.Value)));
}

public sealed record StartMetaLoginQuery : IRequest<string>;

internal sealed class StartMetaLoginHandler(IMetaGraphClient graph, IOAuthStateProtector states, ICurrentUser currentUser, IOptions<AppLinksOptions> links)
    : IRequestHandler<StartMetaLoginQuery, string>
{
    public Task<string> Handle(StartMetaLoginQuery request, CancellationToken cancellationToken)
    {
        if (!graph.IsConfigured)
            throw new ConflictException("Connecting with Facebook isn't available yet. Please contact support.");
        var state = states.Create(currentUser.AgencyId, currentUser.UserId);
        return Task.FromResult(graph.BuildLoginUrl(state, MetaLoginLinks.RedirectUri(links.Value)));
    }
}

public sealed record CompleteMetaLoginCommand(string Code, string State) : IRequest<Guid>;

internal sealed class CompleteMetaLoginValidator : AbstractValidator<CompleteMetaLoginCommand>
{
    public CompleteMetaLoginValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.State).NotEmpty().MaximumLength(2000);
    }
}

internal sealed class CompleteMetaLoginHandler(
    IApplicationDbContext db,
    IMetaGraphClient graph,
    IOAuthStateProtector states,
    ITokenProtector tokenProtector,
    ICurrentUser currentUser,
    IOptions<AppLinksOptions> links,
    TimeProvider time) : IRequestHandler<CompleteMetaLoginCommand, Guid>
{
    public async Task<Guid> Handle(CompleteMetaLoginCommand request, CancellationToken cancellationToken)
    {
        // The state must be ours, recent, and started by this same user (blocks CSRF/login mix-ups).
        var state = states.Read(request.State);
        if (state is not { } s || s.AgencyId != currentUser.AgencyId || s.UserId != currentUser.UserId)
            throw new ConflictException("This Facebook sign-in link expired or belongs to someone else. Start again.");

        var result = await graph.CompleteLoginAsync(request.Code, MetaLoginLinks.RedirectUri(links.Value), cancellationToken);
        var now = time.GetUtcNow();

        // Old unfinished sessions of this user are no longer needed.
        var stale = await db.MetaConnectSessions.Where(x => x.UserId == currentUser.UserId && (x.CompletedAt == null || x.ExpiresAt < now)).ToListAsync(cancellationToken);
        db.MetaConnectSessions.RemoveRange(stale);

        var session = MetaConnectSession.Start(currentUser.AgencyId, currentUser.UserId, result.FacebookUserId, result.FacebookUserName,
            tokenProtector.Protect(result.LongLivedUserToken), result.TokenExpiresAt, result.Pages, result.AdAccounts, now);
        db.MetaConnectSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return session.Id;
    }
}

public sealed record MetaConnectSessionDto(
    Guid Id,
    string FacebookUserName,
    DateTimeOffset? TokenExpiresAt,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<MetaPageOption> Pages,
    IReadOnlyList<MetaAdAccountOption> AdAccounts,
    // Pages of this agency already connected (shown as "reconnect").
    IReadOnlyList<string> AlreadyConnectedPageIds);

public sealed record GetMetaConnectSessionQuery(Guid SessionId) : IRequest<MetaConnectSessionDto>;

internal sealed class GetMetaConnectSessionHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetMetaConnectSessionQuery, MetaConnectSessionDto>
{
    public async Task<MetaConnectSessionDto> Handle(GetMetaConnectSessionQuery request, CancellationToken cancellationToken)
    {
        var session = await db.MetaConnectSessions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.SessionId && x.UserId == currentUser.UserId, cancellationToken);
        if (session is null || !session.IsUsable(time.GetUtcNow()))
            throw new NotFoundException(nameof(MetaConnectSession), request.SessionId);

        var pageIds = session.Pages.Select(p => p.Id).ToList();
        var connected = await db.MetaAccounts.AsNoTracking()
            .Where(m => m.AgencyId == currentUser.AgencyId && pageIds.Contains(m.FacebookPageId) && m.RevokedAt == null)
            .Select(m => m.FacebookPageId)
            .ToListAsync(cancellationToken);
        return new MetaConnectSessionDto(session.Id, session.FacebookUserName, session.TokenExpiresAt, session.ExpiresAt, session.Pages, session.AdAccounts, connected);
    }
}

public sealed record FinishMetaConnectCommand(Guid SessionId, IReadOnlyList<string> PageIds, string? AdAccountId) : IRequest<IReadOnlyList<MetaAccountDto>>;

internal sealed class FinishMetaConnectValidator : AbstractValidator<FinishMetaConnectCommand>
{
    public FinishMetaConnectValidator()
    {
        RuleFor(x => x.PageIds).NotEmpty().WithMessage("Pick at least one Page.").Must(p => p.Count <= 50);
        RuleFor(x => x.AdAccountId).Matches(@"^act_\d+$").When(x => x.AdAccountId is not null);
    }
}

internal sealed class FinishMetaConnectHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<FinishMetaConnectCommand, IReadOnlyList<MetaAccountDto>>
{
    public async Task<IReadOnlyList<MetaAccountDto>> Handle(FinishMetaConnectCommand request, CancellationToken cancellationToken)
    {
        var session = await db.MetaConnectSessions.SingleOrDefaultAsync(x => x.Id == request.SessionId && x.UserId == currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException(nameof(MetaConnectSession), request.SessionId);
        var now = time.GetUtcNow();
        var picked = session.Complete(request.PageIds, request.AdAccountId, now);

        // Every Page stores the long-lived *user* token: the publish workflow exchanges it for the
        // Page token at publish time, and ads need the user token (ads_management) anyway.
        var accounts = new List<MetaAccountDto>();
        foreach (var page in picked)
        {
            var account = await MetaAccountUpsert.UpsertAsync(db, currentUser.AgencyId, page.Id, page.Name, page.InstagramBusinessAccountId,
                request.AdAccountId, session.ProtectedUserToken, session.TokenExpiresAt, session.FacebookUserId, now, cancellationToken);
            accounts.Add(MetaAccountDto.From(account));
        }
        await db.SaveChangesAsync(cancellationToken);
        return accounts;
    }
}

/// <summary>Stops using a Page: its token is deleted, its publishing history stays. Reconnect any time.</summary>
public sealed record DisconnectMetaAccountCommand(Guid MetaAccountId) : IRequest;

internal sealed class DisconnectMetaAccountHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<DisconnectMetaAccountCommand>
{
    public async Task Handle(DisconnectMetaAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await db.MetaAccounts.SingleOrDefaultAsync(m => m.Id == request.MetaAccountId && m.AgencyId == currentUser.AgencyId, cancellationToken)
            ?? throw new NotFoundException(nameof(MetaAccount), request.MetaAccountId);
        account.Revoke("Disconnected in TravelPromo.", time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }
}

// ── Facebook → us: deauthorize and data deletion (signed with the app secret) ──

public sealed record MetaDeauthorizedCommand(string SignedRequest, bool DeleteData) : IRequest<MetaDeauthorizedResult>;

public sealed record MetaDeauthorizedResult(bool Valid, string ConfirmationCode, int AccountsRevoked);

internal sealed class MetaDeauthorizedHandler(IApplicationDbContext db, IMetaGraphClient graph, TimeProvider time, ILogger<MetaDeauthorizedHandler> logger)
    : IRequestHandler<MetaDeauthorizedCommand, MetaDeauthorizedResult>
{
    public async Task<MetaDeauthorizedResult> Handle(MetaDeauthorizedCommand request, CancellationToken cancellationToken)
    {
        var facebookUserId = graph.ParseSignedRequest(request.SignedRequest);
        if (facebookUserId is null)
        {
            logger.LogWarning("Rejected a Meta {Kind} callback with an invalid signature", request.DeleteData ? "data-deletion" : "deauthorize");
            return new MetaDeauthorizedResult(false, string.Empty, 0);
        }

        var now = time.GetUtcNow();
        var accounts = await db.MetaAccounts.Where(m => m.FacebookUserId == facebookUserId).ToListAsync(cancellationToken);
        foreach (var account in accounts)
            account.Revoke(request.DeleteData ? "Facebook data deletion requested." : "TravelPromo was removed from the Facebook account.", now);
        // Anything else we hold from that Facebook user: unfinished login sessions.
        db.MetaConnectSessions.RemoveRange(await db.MetaConnectSessions.Where(x => x.FacebookUserId == facebookUserId).ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Meta {Kind}: revoked {Count} account(s)", request.DeleteData ? "data deletion" : "deauthorize", accounts.Count);
        return new MetaDeauthorizedResult(true, $"tp-{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(facebookUserId)))[..16]}", accounts.Count);
    }
}

// ── Scheduler: token health ───────────────────────────────────────────────────

/// <summary>Every few hours, asks Facebook whether stored tokens still work and flags the dead ones.</summary>
public sealed record CheckMetaTokensCommand : IRequest<int>;

internal sealed class CheckMetaTokensHandler(IApplicationDbContext db, IMetaGraphClient graph, ITokenProtector tokenProtector, TimeProvider time, ILogger<CheckMetaTokensHandler> logger)
    : IRequestHandler<CheckMetaTokensCommand, int>
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private static DateTimeOffset _lastRun = DateTimeOffset.MinValue;

    public async Task<int> Handle(CheckMetaTokensCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (!graph.IsConfigured || now - _lastRun < Interval) return 0;
        _lastRun = now;

        var accounts = await db.MetaAccounts.Where(m => m.RevokedAt == null && m.ProtectedAccessToken != "").ToListAsync(cancellationToken);
        var revoked = 0;
        foreach (var group in accounts.GroupBy(a => a.ProtectedAccessToken))
        {
            string token;
            try { token = tokenProtector.Unprotect(group.Key); }
            catch { continue; } // key ring issue: leave for the publish path to report

            if (await graph.IsTokenValidAsync(token, cancellationToken) is not false) continue;
            foreach (var account in group)
            {
                account.Revoke("Facebook says this connection no longer works. Reconnect the Page.", now);
                revoked++;
            }
        }
        if (revoked > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning("Token health check revoked {Count} Meta account(s)", revoked);
        }
        return revoked;
    }
}
