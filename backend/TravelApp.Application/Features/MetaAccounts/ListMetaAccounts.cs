using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.MetaAccounts;

namespace TravelApp.Application.Features.MetaAccounts;

/// <summary>A connected account as shown to clients — never includes the token.</summary>
public sealed record MetaAccountDto(
    Guid Id,
    string FacebookPageId,
    string PageName,
    string? InstagramBusinessAccountId,
    string? AdAccountId,
    DateTimeOffset? TokenExpiresAt,
    DateTimeOffset ConnectedAt,
    // Connected through Facebook Login (vs a pasted token).
    bool ViaFacebookLogin,
    DateTimeOffset? RevokedAt,
    string? RevokedReason)
{
    public static MetaAccountDto From(MetaAccount account) => new(
        account.Id, account.FacebookPageId, account.PageName, account.InstagramBusinessAccountId,
        account.AdAccountId, account.TokenExpiresAt, account.ConnectedAt, account.FacebookUserId is not null, account.RevokedAt, account.RevokedReason);
}

public sealed record ListMetaAccountsQuery : IRequest<IReadOnlyList<MetaAccountDto>>;

internal sealed class ListMetaAccountsHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<ListMetaAccountsQuery, IReadOnlyList<MetaAccountDto>>
{
    public async Task<IReadOnlyList<MetaAccountDto>> Handle(ListMetaAccountsQuery request, CancellationToken cancellationToken) =>
        await db.MetaAccounts.AsNoTracking()
            .Where(m => m.AgencyId == currentUser.AgencyId)
            .OrderBy(m => m.PageName)
            .Select(m => new MetaAccountDto(
                m.Id, m.FacebookPageId, m.PageName, m.InstagramBusinessAccountId, m.AdAccountId, m.TokenExpiresAt, m.ConnectedAt,
                m.FacebookUserId != null, m.RevokedAt, m.RevokedReason))
            .ToListAsync(cancellationToken);
}
