using TravelApp.Domain.MetaAccounts;

namespace TravelApp.Application.Common.Interfaces;

/// <summary>What one Facebook Login yields: a long-lived user token and what it can manage.</summary>
public sealed record MetaLoginResult(
    string FacebookUserId,
    string FacebookUserName,
    string LongLivedUserToken,
    DateTimeOffset? TokenExpiresAt,
    IReadOnlyList<MetaPageOption> Pages,
    IReadOnlyList<MetaAdAccountOption> AdAccounts);

/// <summary>An ad as Meta reports it. Budgets are in the account currency's major units.</summary>
public sealed record MetaAdState(string Status, string? AdSetId, string? CampaignId, decimal? DailyBudget, string? Currency, DateTimeOffset? EndTime);

/// <summary>Lifetime metrics of one item; null where Meta doesn't report the metric for it.</summary>
public sealed record MetaMetrics(long? Reach, long? Views, long? VideoPlays, long? Engagements, long? Clicks, decimal? Spend)
{
    public bool IsEmpty => Reach is null && Views is null && VideoPlays is null && Engagements is null && Clicks is null && Spend is null;
}

/// <summary>Facebook Login (OAuth) and Graph API calls made directly by the API.</summary>
public interface IMetaGraphClient
{
    // ── Insights and ads (all throw UpstreamServiceException with Meta's message) ──

    /// <summary>The Page token for a Page the user token manages (needed for Page post insights).</summary>
    Task<string> GetPageTokenAsync(string pageId, string userToken, CancellationToken cancellationToken);

    Task<MetaMetrics> GetFacebookPostMetricsAsync(string postId, string pageToken, CancellationToken cancellationToken);

    Task<MetaMetrics> GetInstagramMediaMetricsAsync(string mediaId, string token, CancellationToken cancellationToken);

    Task<MetaAdState> GetAdAsync(string adId, string token, CancellationToken cancellationToken);

    Task<MetaMetrics> GetAdMetricsAsync(string adId, string token, CancellationToken cancellationToken);

    /// <summary>Sets ACTIVE / PAUSED on a campaign, ad set or ad.</summary>
    Task SetStatusAsync(string objectId, string status, string token, CancellationToken cancellationToken);

    /// <summary>Updates an ad set's daily budget (major units, converted per currency) and/or end time.</summary>
    Task UpdateAdSetAsync(string adSetId, decimal? dailyBudget, string? currency, DateTimeOffset? endTime, bool clearEndTime, string token, CancellationToken cancellationToken);

    /// <summary>False until META_APP_ID and META_APP_SECRET are configured.</summary>
    bool IsConfigured { get; }

    string BuildLoginUrl(string state, string redirectUri);

    /// <exception cref="Exceptions.UpstreamServiceException">Facebook rejected the code or is unreachable.</exception>
    Task<MetaLoginResult> CompleteLoginAsync(string code, string redirectUri, CancellationToken cancellationToken);

    /// <summary>Asks Facebook whether a token still works. Null when that can't be determined (network, not configured).</summary>
    Task<bool?> IsTokenValidAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>Verifies a <c>signed_request</c> (deauthorize / data deletion callbacks) and returns its app-scoped user id.</summary>
    string? ParseSignedRequest(string signedRequest);
}

/// <summary>Tamper-proof, time-limited OAuth <c>state</c> bound to the agency and user who started the login.</summary>
public interface IOAuthStateProtector
{
    string Create(Guid agencyId, Guid userId);

    /// <summary>Null when the state is forged, expired or malformed.</summary>
    (Guid AgencyId, Guid UserId)? Read(string state);
}
