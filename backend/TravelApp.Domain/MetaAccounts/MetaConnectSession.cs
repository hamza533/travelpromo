using TravelApp.Domain.Common;

namespace TravelApp.Domain.MetaAccounts;

public sealed record MetaPageOption(string Id, string Name, string? InstagramBusinessAccountId, string? InstagramUsername);

public sealed record MetaAdAccountOption(string Id, string Name, string? Currency);

/// <summary>
/// The result of one Facebook Login: the encrypted long-lived user token plus the Pages and ad
/// accounts it can manage, held briefly while the user picks which Pages to connect.
/// </summary>
public sealed class MetaConnectSession : Entity
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    private readonly List<MetaPageOption> _pages = [];
    private readonly List<MetaAdAccountOption> _adAccounts = [];

    private MetaConnectSession() { }

    public Guid AgencyId { get; private set; }
    public Guid UserId { get; private set; }
    public string FacebookUserId { get; private set; } = null!;
    public string FacebookUserName { get; private set; } = null!;
    public string ProtectedUserToken { get; private set; } = null!;
    public DateTimeOffset? TokenExpiresAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public IReadOnlyList<MetaPageOption> Pages => _pages;
    public IReadOnlyList<MetaAdAccountOption> AdAccounts => _adAccounts;

    public static MetaConnectSession Start(
        Guid agencyId,
        Guid userId,
        string facebookUserId,
        string facebookUserName,
        string protectedUserToken,
        DateTimeOffset? tokenExpiresAt,
        IEnumerable<MetaPageOption> pages,
        IEnumerable<MetaAdAccountOption> adAccounts,
        DateTimeOffset now)
    {
        var session = new MetaConnectSession
        {
            AgencyId = agencyId,
            UserId = userId,
            FacebookUserId = facebookUserId,
            FacebookUserName = facebookUserName,
            ProtectedUserToken = protectedUserToken,
            TokenExpiresAt = tokenExpiresAt,
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
        };
        session._pages.AddRange(pages.DistinctBy(p => p.Id));
        session._adAccounts.AddRange(adAccounts.DistinctBy(a => a.Id));
        return session;
    }

    public bool IsUsable(DateTimeOffset now) => CompletedAt is null && ExpiresAt > now;

    /// <summary>Validates the picks against what Facebook returned and closes the session.</summary>
    public IReadOnlyList<MetaPageOption> Complete(IReadOnlyCollection<string> pageIds, string? adAccountId, DateTimeOffset now)
    {
        if (!IsUsable(now)) throw new DomainException("This Facebook sign-in has expired. Connect again.");
        if (pageIds.Count == 0) throw new DomainException("Pick at least one Page.");
        var picked = _pages.Where(p => pageIds.Contains(p.Id)).ToList();
        if (picked.Count != pageIds.Distinct().Count()) throw new DomainException("Pick Pages from the list Facebook returned.");
        if (adAccountId is not null && _adAccounts.All(a => a.Id != adAccountId))
            throw new DomainException("Pick an ad account from the list Facebook returned.");
        CompletedAt = now;
        return picked;
    }
}
