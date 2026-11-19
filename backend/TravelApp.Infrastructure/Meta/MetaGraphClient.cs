using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.MetaAccounts;

namespace TravelApp.Infrastructure.Meta;

public sealed class MetaOptions
{
    public const string SectionName = "Meta";

    /// <summary>App ID from developers.facebook.com → your app → Settings → Basic.</summary>
    public string? AppId { get; init; }
    public string? AppSecret { get; init; }
    /// <summary>Optional Facebook Login for Business configuration id (replaces the scope list).</summary>
    public string? LoginConfigId { get; init; }
    public string GraphVersion { get; init; } = "v24.0";

    /// <summary>Graph API origin. Only overridden to point at a local mock in tests.</summary>
    public string GraphBaseUrl { get; init; } = "https://graph.facebook.com";

    /// <summary>Organic posting + Instagram + ads. Used when no LoginConfigId is set.</summary>
    public string Scopes { get; init; } =
        "pages_show_list,pages_read_engagement,pages_manage_posts,read_insights,instagram_basic,instagram_content_publish,instagram_manage_insights,business_management,ads_management,ads_read,pages_manage_ads";
}

/// <summary>Facebook Login and the few Graph calls the API makes itself (the publish workflow does the rest).</summary>
internal sealed class MetaGraphClient(HttpClient http, IOptions<MetaOptions> options, ILogger<MetaGraphClient> logger) : IMetaGraphClient
{
    private MetaOptions O => options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(O.AppId) && !string.IsNullOrWhiteSpace(O.AppSecret);

    private string Graph(string path) => $"{O.GraphBaseUrl.TrimEnd('/')}/{O.GraphVersion}/{path.TrimStart('/')}";

    // ── Insights and ads ──────────────────────────────────────────────────────

    /// <summary>Currencies Meta budgets in whole units (no cents).</summary>
    private static readonly HashSet<string> ZeroDecimalCurrencies = ["JPY", "KRW", "VND", "CLP", "ISK", "PYG", "HUF", "TWD"];

    private static decimal MinorFactor(string? currency) => currency is not null && ZeroDecimalCurrencies.Contains(currency) ? 1 : 100;

    public async Task<string> GetPageTokenAsync(string pageId, string userToken, CancellationToken cancellationToken)
    {
        var page = await GetAsync<JsonElement>(Graph($"{pageId}?fields=access_token"), userToken, cancellationToken);
        return page.TryGetProperty("access_token", out var t) && t.GetString() is { Length: > 0 } token
            ? token
            : throw new UpstreamServiceException("Facebook: this connection can't read the Page (no Page token). Reconnect the Page.");
    }

    public async Task<MetaMetrics> GetFacebookPostMetricsAsync(string postId, string pageToken, CancellationToken cancellationToken)
    {
        var m = await InsightMetricsAsync(postId, ["post_impressions_unique", "post_impressions", "post_video_views", "post_clicks"], pageToken, cancellationToken);
        long? engagements = null;
        try
        {
            var p = await GetAsync<JsonElement>(Graph($"{postId}?fields=reactions.summary(total_count).limit(0),comments.summary(total_count).limit(0),shares"), pageToken, cancellationToken);
            engagements = Summary(p, "reactions") + Summary(p, "comments") + (p.TryGetProperty("shares", out var s) && s.TryGetProperty("count", out var c) ? c.GetInt64() : 0);
        }
        catch (UpstreamServiceException) { /* engagement counts are best-effort */ }

        return new MetaMetrics(m.GetValueOrDefault("post_impressions_unique"), m.GetValueOrDefault("post_impressions"),
            m.GetValueOrDefault("post_video_views"), engagements, m.GetValueOrDefault("post_clicks"), null);
    }

    public async Task<MetaMetrics> GetInstagramMediaMetricsAsync(string mediaId, string token, CancellationToken cancellationToken)
    {
        var m = await InsightMetricsAsync(mediaId, ["reach", "views", "total_interactions", "likes", "comments", "shares", "saved"], token, cancellationToken);
        var interactions = m.GetValueOrDefault("total_interactions")
            ?? (m.Keys.Any(k => k is "likes" or "comments" or "shares" or "saved")
                ? (m.GetValueOrDefault("likes") ?? 0) + (m.GetValueOrDefault("comments") ?? 0) + (m.GetValueOrDefault("shares") ?? 0) + (m.GetValueOrDefault("saved") ?? 0)
                : null);
        // Instagram "views" counts plays for Reels and impressions for images.
        return new MetaMetrics(m.GetValueOrDefault("reach"), m.GetValueOrDefault("views"), null, interactions, null, null);
    }

    public async Task<MetaAdState> GetAdAsync(string adId, string token, CancellationToken cancellationToken)
    {
        var ad = await GetAsync<JsonElement>(Graph($"{adId}?fields=effective_status,adset_id,campaign_id,account_id,adset{{daily_budget,end_time}}"), token, cancellationToken);
        string? currency = null;
        if (ad.TryGetProperty("account_id", out var acct) && acct.GetString() is { } accountId)
        {
            var account = await GetAsync<JsonElement>(Graph($"act_{accountId}?fields=currency"), token, cancellationToken);
            currency = account.TryGetProperty("currency", out var cur) ? cur.GetString() : null;
        }

        decimal? budget = null;
        DateTimeOffset? end = null;
        if (ad.TryGetProperty("adset", out var set))
        {
            // Without the currency the minor-unit factor is unknown: keep the stored budget.
            if (currency is not null && set.TryGetProperty("daily_budget", out var b) && decimal.TryParse(b.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var minor))
                budget = minor / MinorFactor(currency);
            if (set.TryGetProperty("end_time", out var e) && DateTimeOffset.TryParse(e.GetString(), System.Globalization.CultureInfo.InvariantCulture, out var endTime))
                end = endTime;
        }

        return new MetaAdState(
            ad.TryGetProperty("effective_status", out var st) ? st.GetString() ?? "UNKNOWN" : "UNKNOWN",
            ad.TryGetProperty("adset_id", out var a) ? a.GetString() : null,
            ad.TryGetProperty("campaign_id", out var cmp) ? cmp.GetString() : null,
            budget, currency, end);
    }

    public async Task<MetaMetrics> GetAdMetricsAsync(string adId, string token, CancellationToken cancellationToken)
    {
        var result = await GetAsync<JsonElement>(Graph($"{adId}/insights?fields=reach,impressions,clicks,spend,actions&date_preset=maximum"), token, cancellationToken);
        if (!result.TryGetProperty("data", out var data) || data.GetArrayLength() == 0) return new MetaMetrics(0, 0, 0, 0, 0, 0); // no delivery yet
        var row = data[0];
        long? Num(string name) => row.TryGetProperty(name, out var v) && long.TryParse(v.ToString(), out var n) ? n : null;
        // Tolerant parsing: a malformed action row is skipped rather than failing the whole sync.
        long? Action(string type) => row.TryGetProperty("actions", out var actions) && actions.ValueKind == JsonValueKind.Array
            ? actions.EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("action_type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() == type)
                .Select(x => x.TryGetProperty("value", out var v) && long.TryParse(v.ToString(), out var n) ? n : 0)
                .Sum()
            : null;
        decimal? spend = row.TryGetProperty("spend", out var s) && decimal.TryParse(s.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null;
        return new MetaMetrics(Num("reach"), Num("impressions"), Action("video_view"), Action("post_engagement"), Num("clicks"), spend);
    }

    public Task SetStatusAsync(string objectId, string status, string token, CancellationToken cancellationToken) =>
        PostAsync(objectId, new Dictionary<string, string> { ["status"] = status }, token, cancellationToken);

    public Task UpdateAdSetAsync(string adSetId, decimal? dailyBudget, string? currency, DateTimeOffset? endTime, bool clearEndTime, string token, CancellationToken cancellationToken)
    {
        if (dailyBudget is not null && string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("The ad account currency is required to send a budget.", nameof(currency));
        var form = new Dictionary<string, string>();
        if (dailyBudget is { } budget) form["daily_budget"] = Math.Round(budget * MinorFactor(currency)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (endTime is { } end) form["end_time"] = end.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        else if (clearEndTime) form["end_time"] = "0";
        return form.Count == 0 ? Task.CompletedTask : PostAsync(adSetId, form, token, cancellationToken);
    }

    /// <summary>
    /// Reads /insights metrics. Meta keeps renaming organic metrics, and one unknown name fails the
    /// whole request, so it asks for all at once and falls back to one-by-one, skipping refused ones.
    /// </summary>
    private async Task<Dictionary<string, long?>> InsightMetricsAsync(string objectId, string[] metrics, string token, CancellationToken cancellationToken)
    {
        try
        {
            return ParseInsights(await GetAsync<JsonElement>(Graph($"{objectId}/insights?metric={string.Join(',', metrics)}"), token, cancellationToken));
        }
        catch (UpstreamServiceException batchError)
        {
            var result = new Dictionary<string, long?>();
            foreach (var metric in metrics)
            {
                try
                {
                    foreach (var (k, v) in ParseInsights(await GetAsync<JsonElement>(Graph($"{objectId}/insights?metric={metric}"), token, cancellationToken)))
                        result[k] = v;
                }
                catch (UpstreamServiceException) { /* metric not available for this item */ }
            }
            if (result.Count == 0) throw batchError; // nothing worked: report the real reason (token, permission…)
            return result;
        }
    }

    private static Dictionary<string, long?> ParseInsights(JsonElement body)
    {
        var result = new Dictionary<string, long?>();
        if (!body.TryGetProperty("data", out var data)) return result;
        foreach (var metric in data.EnumerateArray())
        {
            var name = metric.GetProperty("name").GetString()!;
            if (metric.TryGetProperty("values", out var values) && values.GetArrayLength() > 0 && values[values.GetArrayLength() - 1].TryGetProperty("value", out var value))
                result[name] = value.ValueKind == JsonValueKind.Number ? value.GetInt64() : null;
            else if (metric.TryGetProperty("total_value", out var total) && total.TryGetProperty("value", out var tv) && tv.ValueKind == JsonValueKind.Number)
                result[name] = tv.GetInt64();
        }
        return result;
    }

    private static long Summary(JsonElement post, string edge) =>
        post.TryGetProperty(edge, out var e) && e.TryGetProperty("summary", out var s) && s.TryGetProperty("total_count", out var c) ? c.GetInt64() : 0;

    private async Task PostAsync(string path, Dictionary<string, string> form, string token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Graph(path)) { Content = new FormUrlEncodedContent(form) };
        request.Headers.Authorization = new("Bearer", token);
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new UpstreamServiceException("Facebook is unreachable. Try again in a moment.", ex);
        }
        using (response)
        {
            if (response.IsSuccessStatusCode) return;
            var error = await response.Content.ReadFromJsonAsync<ErrorEnvelope>(cancellationToken).ConfigureAwait(false);
            throw new UpstreamServiceException($"Facebook: {error?.Error?.Message ?? $"HTTP {(int)response.StatusCode}"}");
        }
    }

    public string BuildLoginUrl(string state, string redirectUri)
    {
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = O.AppId,
            ["redirect_uri"] = redirectUri,
            ["state"] = state,
            ["response_type"] = "code",
        };
        if (!string.IsNullOrWhiteSpace(O.LoginConfigId)) query["config_id"] = O.LoginConfigId;
        else query["scope"] = O.Scopes;
        return QueryHelpers.AddQueryString($"https://www.facebook.com/{O.GraphVersion}/dialog/oauth", query);
    }

    public async Task<MetaLoginResult> CompleteLoginAsync(string code, string redirectUri, CancellationToken cancellationToken)
    {
        // 1) code → short-lived user token (redirect_uri must match the dialog's exactly).
        var shortLived = await GetAsync<TokenResponse>(QueryHelpers.AddQueryString(Graph("oauth/access_token"), new Dictionary<string, string?>
        {
            ["client_id"] = O.AppId, ["client_secret"] = O.AppSecret, ["redirect_uri"] = redirectUri, ["code"] = code,
        }), null, cancellationToken);

        // 2) → long-lived (~60 days) user token. Page tokens derived from it don't expire.
        var longLived = await GetAsync<TokenResponse>(QueryHelpers.AddQueryString(Graph("oauth/access_token"), new Dictionary<string, string?>
        {
            ["grant_type"] = "fb_exchange_token", ["client_id"] = O.AppId, ["client_secret"] = O.AppSecret, ["fb_exchange_token"] = shortLived.AccessToken,
        }), null, cancellationToken);
        var token = longLived.AccessToken;

        var me = await GetAsync<MeResponse>(Graph("me?fields=id,name"), token, cancellationToken);
        var pages = await GetAsync<ListResponse<PageResponse>>(
            Graph("me/accounts?fields=id,name,instagram_business_account{id,username}&limit=100"), token, cancellationToken);

        // Ad accounts need ads_management; without it the login still works for organic posting.
        IReadOnlyList<MetaAdAccountOption> adAccounts = [];
        try
        {
            var ads = await GetAsync<ListResponse<AdAccountResponse>>(Graph("me/adaccounts?fields=id,name,currency,account_status&limit=100"), token, cancellationToken);
            adAccounts = [.. ads.Data.Where(a => a.AccountStatus is null or 1).Select(a => new MetaAdAccountOption(a.Id, a.Name ?? a.Id, a.Currency))];
        }
        catch (UpstreamServiceException ex)
        {
            logger.LogInformation("No ad accounts listed for Facebook user {UserId}: {Message}", me.Id, ex.Message);
        }

        return new MetaLoginResult(
            me.Id,
            me.Name ?? "Facebook user",
            token,
            longLived.ExpiresIn is > 0 ? DateTimeOffset.UtcNow.AddSeconds(longLived.ExpiresIn.Value) : null,
            [.. pages.Data.Select(p => new MetaPageOption(p.Id, p.Name, p.Instagram?.Id, p.Instagram?.Username))],
            adAccounts);
    }

    public async Task<bool?> IsTokenValidAsync(string accessToken, CancellationToken cancellationToken)
    {
        if (!IsConfigured) return null;
        try
        {
            var url = QueryHelpers.AddQueryString(Graph("debug_token"), new Dictionary<string, string?>
            {
                ["input_token"] = accessToken, ["access_token"] = $"{O.AppId}|{O.AppSecret}",
            });
            var result = await GetAsync<DebugTokenResponse>(url, null, cancellationToken);
            return result.Data?.IsValid;
        }
        catch (UpstreamServiceException)
        {
            return null;
        }
    }

    public string? ParseSignedRequest(string signedRequest)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(signedRequest)) return null;
        var parts = signedRequest.Split('.', 2);
        if (parts.Length != 2) return null;
        try
        {
            var signature = WebEncoders.Base64UrlDecode(parts[0]);
            var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(O.AppSecret!), Encoding.UTF8.GetBytes(parts[1]));
            if (!CryptographicOperations.FixedTimeEquals(signature, expected)) return null;
            var payload = JsonSerializer.Deserialize<SignedRequestPayload>(WebEncoders.Base64UrlDecode(parts[1]));
            return payload?.Algorithm?.Equals("HMAC-SHA256", StringComparison.OrdinalIgnoreCase) == true ? payload.UserId : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>GET with the token in a header (never in URLs we log); Meta's error message on failure.</summary>
    private async Task<T> GetAsync<T>(string url, string? accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (accessToken is not null) request.Headers.Authorization = new("Bearer", accessToken);
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new UpstreamServiceException("Facebook is unreachable. Try again in a moment.", ex);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
                return await response.Content.ReadFromJsonAsync<T>(cancellationToken) ?? throw new UpstreamServiceException("Facebook returned an empty response.");
            var error = await response.Content.ReadFromJsonAsync<ErrorEnvelope>(cancellationToken).ConfigureAwait(false);
            throw new UpstreamServiceException($"Facebook: {error?.Error?.Message ?? $"HTTP {(int)response.StatusCode}"}");
        }
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string AccessToken, [property: JsonPropertyName("expires_in")] long? ExpiresIn);
    private sealed record MeResponse([property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("name")] string? Name);
    private sealed record ListResponse<T>([property: JsonPropertyName("data")] List<T> Data);
    private sealed record InstagramRef([property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("username")] string? Username);
    private sealed record PageResponse(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("instagram_business_account")] InstagramRef? Instagram);
    private sealed record AdAccountResponse(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("currency")] string? Currency,
        [property: JsonPropertyName("account_status")] int? AccountStatus);
    private sealed record DebugTokenData([property: JsonPropertyName("is_valid")] bool IsValid);
    private sealed record DebugTokenResponse([property: JsonPropertyName("data")] DebugTokenData? Data);
    private sealed record ErrorBody([property: JsonPropertyName("message")] string? Message);
    private sealed record ErrorEnvelope([property: JsonPropertyName("error")] ErrorBody? Error);
    private sealed record SignedRequestPayload(
        [property: JsonPropertyName("algorithm")] string? Algorithm,
        [property: JsonPropertyName("user_id")] string? UserId);
}

/// <summary>OAuth state via Data Protection: encrypted, authenticated, valid for 10 minutes.</summary>
internal sealed class OAuthStateProtector(IDataProtectionProvider provider) : IOAuthStateProtector
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly ITimeLimitedDataProtector _protector = provider.CreateProtector("TravelApp.MetaOAuthState").ToTimeLimitedDataProtector();

    public string Create(Guid agencyId, Guid userId) =>
        _protector.Protect($"{agencyId:N}|{userId:N}|{Guid.NewGuid():N}", Lifetime);

    public (Guid AgencyId, Guid UserId)? Read(string state)
    {
        try
        {
            var parts = _protector.Unprotect(state).Split('|');
            return parts.Length == 3 && Guid.TryParse(parts[0], out var agency) && Guid.TryParse(parts[1], out var user) ? (agency, user) : null;
        }
        catch (CryptographicException)
        {
            return null; // forged, tampered or expired
        }
    }
}
