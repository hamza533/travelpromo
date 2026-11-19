using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.WhatsApp;
using TravelApp.Infrastructure.Meta;

namespace TravelApp.Infrastructure.WhatsApp;

/// <summary>
/// WhatsApp Business Platform (Cloud API) over the Graph API. Access goes in the Authorization
/// header, never the URL. Meta's error codes for the common cases are turned into plain words.
/// </summary>
internal sealed class WhatsAppCloudClient(
    HttpClient http,
    IOptions<MetaOptions> meta,
    IOptions<WhatsAppOptions> options,
    ILogger<WhatsAppCloudClient> logger) : IWhatsAppClient
{
    private string Graph(string path) => $"{meta.Value.GraphBaseUrl.TrimEnd('/')}/{options.Value.GraphVersion}/{path.TrimStart('/')}";

    public Task<string> SendTextAsync(WhatsAppSender sender, WhatsAppRecipient to, string text, CancellationToken ct) =>
        SendAsync(sender, to, "text", new JsonObject { ["body"] = text, ["preview_url"] = true }, ct);

    public Task<string> SendImageAsync(WhatsAppSender sender, WhatsAppRecipient to, string imageUrl, string? caption, CancellationToken ct)
    {
        var image = new JsonObject { ["link"] = imageUrl };
        if (!string.IsNullOrWhiteSpace(caption)) image["caption"] = caption;
        return SendAsync(sender, to, "image", image, ct);
    }

    public Task<string> SendTemplateAsync(WhatsAppSender sender, WhatsAppRecipient to, string templateName, string language,
        IReadOnlyList<string> bodyParameters, CancellationToken ct)
    {
        var template = new JsonObject { ["name"] = templateName, ["language"] = new JsonObject { ["code"] = language } };
        if (bodyParameters.Count > 0)
        {
            var parameters = new JsonArray();
            foreach (var p in bodyParameters) parameters.Add(new JsonObject { ["type"] = "text", ["text"] = p });
            template["components"] = new JsonArray(new JsonObject { ["type"] = "body", ["parameters"] = parameters });
        }
        return SendAsync(sender, to, "template", template, ct);
    }

    private async Task<string> SendAsync(WhatsAppSender sender, WhatsAppRecipient to, string type, JsonObject content, CancellationToken ct)
    {
        var body = new JsonObject { ["messaging_product"] = "whatsapp", ["recipient_type"] = "individual", ["type"] = type, [type] = content };
        // The phone number when WhatsApp shared it; otherwise the customer's business-scoped user id.
        if (!string.IsNullOrWhiteSpace(to.Phone)) body["to"] = to.Phone;
        else body["recipient"] = to.UserId;

        var json = await PostAsync($"{sender.PhoneNumberId}/messages", body, sender.AccessToken, ct);
        return json["messages"]?[0]?["id"]?.GetValue<string>()
               ?? throw new UpstreamServiceException("WhatsApp accepted the message but didn't return its id.");
    }

    public async Task MarkReadAsync(WhatsAppSender sender, string wamid, bool showTyping, CancellationToken ct)
    {
        var body = new JsonObject { ["messaging_product"] = "whatsapp", ["status"] = "read", ["message_id"] = wamid };
        if (showTyping) body["typing_indicator"] = new JsonObject { ["type"] = "text" };
        await PostAsync($"{sender.PhoneNumberId}/messages", body, sender.AccessToken, ct);
    }

    public async Task<WhatsAppMedia> DownloadMediaAsync(string mediaId, string accessToken, CancellationToken ct)
    {
        var info = await GetAsync(mediaId, accessToken, ct);
        var url = info["url"]?.GetValue<string>() ?? throw new UpstreamServiceException("WhatsApp didn't return the media address.");
        var mime = info["mime_type"]?.GetValue<string>() ?? "application/octet-stream";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await SendRawAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw new UpstreamServiceException($"WhatsApp: the media file couldn't be downloaded (HTTP {(int)response.StatusCode}).");
        return new WhatsAppMedia(await response.Content.ReadAsByteArrayAsync(ct), mime);
    }

    public async Task<(string AccessToken, DateTimeOffset? ExpiresAt)> ExchangeSignupCodeAsync(string code, CancellationToken ct)
    {
        var m = meta.Value;
        if (string.IsNullOrWhiteSpace(m.AppId) || string.IsNullOrWhiteSpace(m.AppSecret))
            throw new UpstreamServiceException("WhatsApp signup isn't set up on this server (missing Meta app details).");
        // The app secret has to travel as a parameter here (server-to-server only, never logged).
        var url = Graph($"oauth/access_token?client_id={Uri.EscapeDataString(m.AppId)}&client_secret={Uri.EscapeDataString(m.AppSecret)}&code={Uri.EscapeDataString(code)}");
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        var json = await ReadAsync(request, "oauth/access_token", ct);
        var token = json["access_token"]?.GetValue<string>() ?? throw new UpstreamServiceException("WhatsApp didn't grant access. Try connecting again.");
        DateTimeOffset? expires = json["expires_in"] is JsonValue v && v.TryGetValue<long>(out var seconds) && seconds > 0
            ? DateTimeOffset.UtcNow.AddSeconds(seconds)
            : null;
        return (token, expires);
    }

    public async Task<WhatsAppPhoneInfo> GetPhoneNumberAsync(string phoneNumberId, string accessToken, CancellationToken ct)
    {
        var json = await GetAsync($"{phoneNumberId}?fields=display_phone_number,verified_name,quality_rating", accessToken, ct);
        return new WhatsAppPhoneInfo(
            json["display_phone_number"]?.GetValue<string>() ?? phoneNumberId,
            json["verified_name"]?.GetValue<string>(),
            json["quality_rating"]?.GetValue<string>());
    }

    public Task SubscribeAppAsync(string wabaId, string accessToken, CancellationToken ct) =>
        PostAsync($"{wabaId}/subscribed_apps", new JsonObject(), accessToken, ct);

    public async Task UnsubscribeAppAsync(string wabaId, string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, Graph($"{wabaId}/subscribed_apps"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        await ReadAsync(request, "subscribed_apps", ct);
    }

    public Task RegisterNumberAsync(string phoneNumberId, string accessToken, string pin, CancellationToken ct) =>
        PostAsync($"{phoneNumberId}/register", new JsonObject { ["messaging_product"] = "whatsapp", ["pin"] = pin }, accessToken, ct);

    public async Task RequestPhoneAppSyncAsync(string phoneNumberId, string accessToken, CancellationToken ct)
    {
        foreach (var kind in new[] { "smb_app_state_sync", "history" })
            await PostAsync($"{phoneNumberId}/smb_app_data", new JsonObject { ["messaging_product"] = "whatsapp", ["sync_type"] = kind }, accessToken, ct);
    }

    public async Task<string> CreateTemplateAsync(string wabaId, string accessToken, string name, string category, string language, string body,
        IReadOnlyList<string> exampleParameters, CancellationToken ct)
    {
        var bodyComponent = new JsonObject { ["type"] = "BODY", ["text"] = body };
        if (exampleParameters.Count > 0)
        {
            var row = new JsonArray();
            foreach (var p in exampleParameters) row.Add(p);
            bodyComponent["example"] = new JsonObject { ["body_text"] = new JsonArray(row) };
        }
        var request = new JsonObject
        {
            ["name"] = name,
            ["language"] = language,
            ["category"] = category,
            ["components"] = new JsonArray(bodyComponent),
        };
        var json = await PostAsync($"{wabaId}/message_templates", request, accessToken, ct);
        return json["id"]?.GetValue<string>() ?? throw new UpstreamServiceException("WhatsApp didn't return the template id.");
    }

    // ── HTTP ────────────────────────────────────────────────────────────────────

    private async Task<JsonNode> GetAsync(string path, string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Graph(path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await ReadAsync(request, path, ct);
    }

    private async Task<JsonNode> PostAsync(string path, JsonObject body, string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Graph(path)) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await ReadAsync(request, path, ct);
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new UpstreamServiceException("WhatsApp didn't answer. Try again in a moment.", ex);
        }
    }

    private async Task<JsonNode> ReadAsync(HttpRequestMessage request, string what, CancellationToken ct)
    {
        using var response = await SendRawAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        JsonNode? json = null;
        try { json = string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text); } catch (JsonException) { /* not JSON */ }

        if (response.IsSuccessStatusCode && json?["error"] is null) return json ?? new JsonObject();

        var error = json?["error"];
        var code = error?["code"] is JsonValue c && c.TryGetValue<int>(out var n) ? n : (int?)null;
        var message = error?["error_data"]?["details"]?.GetValue<string>() ?? error?["message"]?.GetValue<string>() ?? $"HTTP {(int)response.StatusCode}";
        logger.LogWarning("WhatsApp call {What} failed: {Code} {Message}", what.Split('?')[0], code, message);
        throw new UpstreamServiceException(Friendly(code, message));
    }

    /// <summary>Meta's codes for the situations agencies actually run into, in plain words.</summary>
    internal static string Friendly(int? code, string message) => code switch
    {
        131047 => "More than 24 hours have passed since the customer's last message, so WhatsApp only allows an approved follow-up.",
        131030 => "This phone isn't on the test number's list of allowed recipients. Add it in Meta's WhatsApp settings.",
        131026 => "WhatsApp couldn't deliver this message to the customer.",
        131021 => "You can't message your own WhatsApp number.",
        131056 => "Too many messages to this customer in a short time. Wait a moment and try again.",
        130429 or 80007 or 4 => "WhatsApp is limiting how fast this number can send. Try again shortly.",
        190 => "Your WhatsApp access has expired. Reconnect in Settings → WhatsApp.",
        10 or 200 => "This app doesn't have permission to use that WhatsApp number. Reconnect in Settings → WhatsApp.",
        132000 or 132001 or 132005 or 132007 or 132012 => $"The follow-up template couldn't be used: {message}",
        _ => $"WhatsApp: {message}",
    };
}
