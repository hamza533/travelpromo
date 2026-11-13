using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;

namespace TravelApp.Infrastructure.Ai;

/// <summary>Shared HTTP plumbing: send with a timeout, classify failures, clean the JSON answer.</summary>
internal static class AiHttp
{
    public static async Task<(HttpStatusCode Status, string Body)> SendAsync(HttpClient http, HttpRequestMessage request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        try
        {
            using var response = await http.SendAsync(request, cts.Token);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(cts.Token));
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiProviderException(AiFailure.Unavailable, $"Timed out after {timeout.TotalSeconds:0}s.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new AiProviderException(AiFailure.Unreachable, ex.Message, ex);
        }
    }

    /// <summary>Maps an HTTP error to what the agency can fix.</summary>
    public static AiProviderException Classify(HttpStatusCode status, string body)
    {
        var text = body.Length > 600 ? body[..600] : body;
        var lower = text.ToLowerInvariant();
        var failure = (int)status switch
        {
            401 => AiFailure.InvalidKey,
            403 => lower.Contains("key") && (lower.Contains("invalid") || lower.Contains("incorrect")) ? AiFailure.InvalidKey : AiFailure.NoAccess,
            402 => AiFailure.Quota,
            404 => AiFailure.UnknownModel,
            429 => lower.Contains("quota") || lower.Contains("credit") || lower.Contains("billing") || lower.Contains("insufficient") ? AiFailure.Quota : AiFailure.Unavailable,
            408 or 409 or >= 500 => AiFailure.Unavailable,
            400 or 422 when lower.Contains("api key") || lower.Contains("api_key") => AiFailure.InvalidKey,
            400 or 422 when lower.Contains("model") && (lower.Contains("not found") || lower.Contains("does not exist") || lower.Contains("unknown") || lower.Contains("invalid model")) => AiFailure.UnknownModel,
            400 or 422 when lower.Contains("image") && (lower.Contains("not support") || lower.Contains("unsupported") || lower.Contains("vision")) => AiFailure.ImagesNotSupported,
            _ => AiFailure.BadRequest,
        };
        return new AiProviderException(failure, $"HTTP {(int)status}: {text}");
    }

    /// <summary>The model's text as JSON: tolerates code fences and prose around one object.</summary>
    public static string CleanJson(string? text)
    {
        var t = (text ?? string.Empty).Trim();
        if (t.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = t.IndexOf('\n');
            t = firstNewline > 0 ? t[(firstNewline + 1)..] : t.Trim('`');
            if (t.EndsWith("```", StringComparison.Ordinal)) t = t[..^3];
            t = t.Trim();
        }
        if (!t.StartsWith('{'))
        {
            var start = t.IndexOf('{');
            var end = t.LastIndexOf('}');
            if (start >= 0 && end > start) t = t[start..(end + 1)];
        }
        try
        {
            using var _ = JsonDocument.Parse(t);
            return t;
        }
        catch (JsonException ex)
        {
            throw new AiProviderException(AiFailure.BadOutput, $"Not JSON: {(t.Length > 200 ? t[..200] : t)}", ex);
        }
    }

    public static bool Mentions(AiProviderException ex, params string[] words) =>
        ex.Failure == AiFailure.BadRequest && words.Any(w => ex.Message.Contains(w, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// OpenAI's chat completions API, which OpenAI, Mistral, DeepSeek, xAI, OpenRouter, Groq and most
/// self-hosted servers speak. Services differ in which options they accept, so a rejected option is
/// dropped and the call retried (strict JSON schema → JSON mode → schema in the prompt).
/// </summary>
internal sealed class OpenAiCompatibleAdapter(HttpClient http)
{
    private sealed record Variant(bool Schema, bool JsonMode, bool Temperature, bool NewTokenParam);

    public async Task<string> GenerateJsonAsync(AiModelTarget target, AiPrompt prompt, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // OpenAI's current models reject custom temperatures and the old max_tokens name.
        var variant = new Variant(true, true, target.Provider != AiProvider.OpenAI && prompt.Temperature is not null, target.Provider == AiProvider.OpenAI);
        // One deadline for the whole call, retries included: the workflow waits only this long, and
        // a provider still working after it gives up would bill the agency for nothing.
        var deadline = DateTimeOffset.UtcNow + timeout;
        for (var attempt = 0; ; attempt++)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining < TimeSpan.FromSeconds(1))
                throw new AiProviderException(AiFailure.Unavailable, $"No time left after {attempt} attempt(s) within {timeout.TotalSeconds:0}s.");
            try
            {
                return await SendAsync(target, prompt, variant, remaining, cancellationToken);
            }
            catch (AiProviderException ex) when (attempt < 4 && Relax(ex, ref variant)) { }
        }
    }

    private static bool Relax(AiProviderException ex, ref Variant v)
    {
        if (v.Temperature && AiHttp.Mentions(ex, "temperature")) { v = v with { Temperature = false }; return true; }
        if (AiHttp.Mentions(ex, "max_tokens", "max_completion_tokens")) { v = v with { NewTokenParam = !v.NewTokenParam }; return true; }
        if (v.Schema && AiHttp.Mentions(ex, "response_format", "json_schema", "schema")) { v = v with { Schema = false }; return true; }
        if (v.JsonMode && AiHttp.Mentions(ex, "response_format", "json_object")) { v = v with { JsonMode = false }; return true; }
        return false;
    }

    private async Task<string> SendAsync(AiModelTarget target, AiPrompt prompt, Variant v, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var system = prompt.System ?? string.Empty;
        if (!v.Schema) system += $"\n\nAnswer with one JSON object only, matching this JSON Schema:\n{prompt.JsonSchema.ToJsonString()}";

        var userContent = new JsonArray { new JsonObject { ["type"] = "text", ["text"] = prompt.UserText } };
        foreach (var image in prompt.Images)
            userContent.Add(new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = $"data:{image.MimeType};base64,{image.Base64Data}" } });

        var body = new JsonObject
        {
            ["model"] = target.Model,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = system.Trim() },
                new JsonObject { ["role"] = "user", ["content"] = prompt.Images.Count == 0 ? prompt.UserText : userContent }),
            [v.NewTokenParam ? "max_completion_tokens" : "max_tokens"] = prompt.MaxOutputTokens,
        };
        if (v.Temperature && prompt.Temperature is { } temperature) body["temperature"] = temperature;
        if (v.Schema)
            body["response_format"] = new JsonObject
            {
                ["type"] = "json_schema",
                ["json_schema"] = new JsonObject { ["name"] = "answer", ["strict"] = true, ["schema"] = prompt.JsonSchema.DeepClone() },
            };
        else if (v.JsonMode)
            body["response_format"] = new JsonObject { ["type"] = "json_object" };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{target.BaseUrl}/chat/completions")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", target.ApiKey);
        var (status, text) = await AiHttp.SendAsync(http, request, timeout, cancellationToken);
        if ((int)status >= 400) throw AiHttp.Classify(status, text);

        var json = JsonNode.Parse(text);
        var choice = json?["choices"]?[0];
        var message = choice?["message"];
        if (message?["refusal"] is JsonValue refusal && refusal.TryGetValue<string>(out var r) && !string.IsNullOrWhiteSpace(r))
            throw new AiProviderException(AiFailure.Refused, r);
        if (choice?["finish_reason"]?.GetValue<string>() is "length")
            throw new AiProviderException(AiFailure.BadOutput, "The answer was cut off (output limit).");
        if (choice?["finish_reason"]?.GetValue<string>() is "content_filter")
            throw new AiProviderException(AiFailure.Refused, "Content filter.");
        return AiHttp.CleanJson(message?["content"]?.GetValue<string>());
    }

    public async Task<IReadOnlyList<string>> ListModelsAsync(AiModelTarget target, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{target.BaseUrl}/models");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", target.ApiKey);
        var (status, text) = await AiHttp.SendAsync(http, request, TimeSpan.FromSeconds(20), cancellationToken);
        if ((int)status >= 400) throw AiHttp.Classify(status, text);
        var data = JsonNode.Parse(text)?["data"] as JsonArray ?? [];
        return [.. data.Select(m => m?["id"]?.GetValue<string>()).OfType<string>().Order(StringComparer.Ordinal).Take(500)];
    }
}

/// <summary>Google's Gemini API with the agency's own key (same family as the built-in model).</summary>
internal sealed class GeminiAdapter(HttpClient http)
{
    public async Task<string> GenerateJsonAsync(AiModelTarget target, AiPrompt prompt, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + timeout; // the retry shares the same time budget
        try
        {
            return await SendAsync(target, prompt, schema: true, timeout, cancellationToken);
        }
        catch (AiProviderException ex) when (AiHttp.Mentions(ex, "responseJsonSchema", "response_json_schema", "schema")
                                              && deadline - DateTimeOffset.UtcNow > TimeSpan.FromSeconds(1))
        {
            return await SendAsync(target, prompt, schema: false, deadline - DateTimeOffset.UtcNow, cancellationToken);
        }
    }

    private async Task<string> SendAsync(AiModelTarget target, AiPrompt prompt, bool schema, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var parts = new JsonArray();
        foreach (var image in prompt.Images)
            parts.Add(new JsonObject { ["inline_data"] = new JsonObject { ["mime_type"] = image.MimeType, ["data"] = image.Base64Data } });
        var userText = schema ? prompt.UserText : $"{prompt.UserText}\n\nAnswer with one JSON object matching this JSON Schema:\n{prompt.JsonSchema.ToJsonString()}";
        parts.Add(new JsonObject { ["text"] = userText });

        var config = new JsonObject { ["responseMimeType"] = "application/json", ["maxOutputTokens"] = prompt.MaxOutputTokens };
        if (schema) config["responseJsonSchema"] = prompt.JsonSchema.DeepClone();
        if (prompt.Temperature is { } temperature) config["temperature"] = temperature;
        var body = new JsonObject
        {
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = parts }),
            ["generationConfig"] = config,
        };
        if (prompt.System is { Length: > 0 } system)
            body["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = system }) };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{target.BaseUrl}/v1beta/models/{Uri.EscapeDataString(target.Model)}:generateContent")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-goog-api-key", target.ApiKey);
        var (status, text) = await AiHttp.SendAsync(http, request, timeout, cancellationToken);
        if ((int)status >= 400) throw AiHttp.Classify(status, text);

        var json = JsonNode.Parse(text);
        if (json?["promptFeedback"]?["blockReason"] is JsonValue blocked) throw new AiProviderException(AiFailure.Refused, blocked.ToString());
        var candidate = json?["candidates"]?[0];
        var finish = candidate?["finishReason"]?.GetValue<string>();
        if (finish is "SAFETY" or "PROHIBITED_CONTENT" or "BLOCKLIST" or "RECITATION") throw new AiProviderException(AiFailure.Refused, finish);
        if (finish is "MAX_TOKENS") throw new AiProviderException(AiFailure.BadOutput, "The answer was cut off (output limit).");
        var answer = string.Concat((candidate?["content"]?["parts"] as JsonArray ?? []).Select(p => p?["text"]?.GetValue<string>()));
        return AiHttp.CleanJson(answer);
    }

    public async Task<IReadOnlyList<string>> ListModelsAsync(AiModelTarget target, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{target.BaseUrl}/v1beta/models?pageSize=200");
        request.Headers.Add("x-goog-api-key", target.ApiKey);
        var (status, text) = await AiHttp.SendAsync(http, request, TimeSpan.FromSeconds(20), cancellationToken);
        if ((int)status >= 400) throw AiHttp.Classify(status, text);
        var models = JsonNode.Parse(text)?["models"] as JsonArray ?? [];
        return [.. models.OfType<JsonObject>()
            .Where(m => m["supportedGenerationMethods"] is JsonArray methods && methods.Any(x => x?.GetValue<string>() == "generateContent"))
            .Select(m => m["name"]?.GetValue<string>()?.Replace("models/", string.Empty, StringComparison.Ordinal))
            .OfType<string>().Order(StringComparer.Ordinal)];
    }
}
