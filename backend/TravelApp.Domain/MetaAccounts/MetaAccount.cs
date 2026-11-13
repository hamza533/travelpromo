using TravelApp.Domain.Common;

namespace TravelApp.Domain.MetaAccounts;

/// <summary>A connected Facebook Page (+ optional Instagram business account and ad account).</summary>
public sealed class MetaAccount : Entity
{
    private MetaAccount() { }

    public Guid AgencyId { get; private set; }
    public string FacebookPageId { get; private set; } = null!;
    public string PageName { get; private set; } = null!;
    public string? InstagramBusinessAccountId { get; private set; }
    /// <summary>Marketing API ad account, in <c>act_123</c> form.</summary>
    public string? AdAccountId { get; private set; }
    /// <summary>Page access token encrypted with Data Protection — never the plaintext.</summary>
    public string ProtectedAccessToken { get; private set; } = null!;
    public DateTimeOffset? TokenExpiresAt { get; private set; }
    public DateTimeOffset ConnectedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    /// <summary>App-scoped Facebook user id of whoever connected via Facebook Login (deauthorize callbacks carry it).</summary>
    public string? FacebookUserId { get; private set; }
    /// <summary>Access was withdrawn (app removed on Facebook, data deletion, or the token stopped working).</summary>
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }

    public bool IsTokenExpired(DateTimeOffset now) => RevokedAt is not null || (TokenExpiresAt is { } expiresAt && expiresAt <= now);

    /// <summary>Drops the token (so it can never be used again) but keeps the Page and its publishing history.</summary>
    public void Revoke(string reason, DateTimeOffset now)
    {
        ProtectedAccessToken = string.Empty;
        RevokedAt ??= now;
        RevokedReason = reason.Length > 300 ? reason[..300] : reason;
        UpdatedAt = now;
    }

    public void SetFacebookUser(string? facebookUserId) => FacebookUserId = facebookUserId;

    public static MetaAccount Connect(
        Guid agencyId,
        string facebookPageId,
        string pageName,
        string? instagramBusinessAccountId,
        string? adAccountId,
        string protectedAccessToken,
        DateTimeOffset? tokenExpiresAt,
        DateTimeOffset now)
    {
        var account = new MetaAccount { AgencyId = agencyId, FacebookPageId = facebookPageId, ConnectedAt = now };
        account.Refresh(pageName, instagramBusinessAccountId, adAccountId, protectedAccessToken, tokenExpiresAt, now);
        return account;
    }

    public void Refresh(
        string pageName,
        string? instagramBusinessAccountId,
        string? adAccountId,
        string protectedAccessToken,
        DateTimeOffset? tokenExpiresAt,
        DateTimeOffset now)
    {
        PageName = pageName.Trim();
        InstagramBusinessAccountId = instagramBusinessAccountId;
        AdAccountId = adAccountId;
        ProtectedAccessToken = protectedAccessToken;
        TokenExpiresAt = tokenExpiresAt;
        // Reconnecting with a fresh token restores a revoked Page.
        RevokedAt = null;
        RevokedReason = null;
        UpdatedAt = now;
    }
}
