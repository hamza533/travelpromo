using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelApp.Application.Common;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.AiModels;

/// <summary>
/// Called by the automation (signed webhook) when a job runs on the agency's own AI model. The
/// request is the same Gemini-format body the workflow would send to the built-in model; the
/// answer comes back in Gemini's response shape, so the workflow's next steps don't change. The
/// agency's key is decrypted here and never leaves the API.
/// </summary>
public sealed record AiGatewayCommand(Guid AgencyId, AiTask Task, JsonElement Request) : IRequest<JsonObject>;

internal sealed class AiGatewayHandler(IApplicationDbContext db, ITokenProtector protector, IAiModelClient client, ILogger<AiGatewayHandler> logger)
    : IRequestHandler<AiGatewayCommand, JsonObject>
{
    private static TimeSpan TimeoutFor(AiTask task) => task switch
    {
        AiTask.Copy => TimeSpan.FromSeconds(150),
        _ => TimeSpan.FromSeconds(60),
    };

    public async Task<JsonObject> Handle(AiGatewayCommand request, CancellationToken cancellationToken)
    {
        var settings = await db.AgencyAiSettings.AsNoTracking().SingleOrDefaultAsync(s => s.AgencyId == request.AgencyId, cancellationToken);
        if (settings is null || !settings.UsesOwnModelFor(request.Task))
            throw new ConflictException("Your AI model isn't set up for this job any more. Check Settings → AI model.");

        var target = AiProviderCatalog.Target(settings.Provider, settings.Model, settings.BaseUrl, protector.Unprotect(settings.ProtectedApiKey));
        var prompt = FromGemini(request.Request);
        try
        {
            var json = await client.GenerateJsonAsync(target, prompt, TimeoutFor(request.Task), cancellationToken);
            return ToGeminiResponse(json);
        }
        catch (AiProviderException ex)
        {
            // Raw provider detail for the operator; the agency sees what to fix.
            logger.LogWarning("Own AI model failed for agency {AgencyId} ({Provider}/{Model}, {Task}): {Failure} {Detail}",
                request.AgencyId, settings.Provider, settings.Model, request.Task, ex.Failure, ex.Message);
            throw new UpstreamServiceException(AiMessages.For(ex.Failure), ex);
        }
    }

    /// <summary>System text, user text and inline images, schema and settings from a Gemini generateContent body.</summary>
    internal static AiPrompt FromGemini(JsonElement body)
    {
        var node = JsonNode.Parse(body.GetRawText()) as JsonObject ?? throw new ConflictException("The AI request was empty.");
        static string Texts(JsonNode? parts) => parts is JsonArray array
            ? string.Join("\n\n", array.OfType<JsonObject>().Select(p => p["text"]?.GetValue<string>()).Where(t => !string.IsNullOrWhiteSpace(t)))
            : string.Empty;

        var system = Texts(node["systemInstruction"]?["parts"] ?? node["system_instruction"]?["parts"]);
        var user = new StringBuilder();
        var images = new List<AiImage>();
        foreach (var content in node["contents"] as JsonArray ?? [])
        {
            foreach (var part in content?["parts"] as JsonArray ?? [])
            {
                if (part is not JsonObject p) continue;
                if (p["text"]?.GetValue<string>() is { Length: > 0 } text) user.AppendLine(text).AppendLine();
                var inline = p["inline_data"] ?? p["inlineData"];
                if (inline is JsonObject data && (data["data"]?.GetValue<string>()) is { Length: > 0 } b64)
                    images.Add(new AiImage(data["mime_type"]?.GetValue<string>() ?? data["mimeType"]?.GetValue<string>() ?? "image/jpeg", b64));
            }
        }

        var config = node["generationConfig"] ?? node["generation_config"];
        var schema = GeminiSchema.ToJsonSchema(config?["responseSchema"] ?? config?["response_schema"]);
        double? temperature = config?["temperature"] is JsonValue t && t.TryGetValue<double>(out var temp) ? temp : null;
        var maxTokens = config?["maxOutputTokens"] is JsonValue m && m.TryGetValue<int>(out var max) ? max : 8192;
        return new AiPrompt(string.IsNullOrWhiteSpace(system) ? null : system, user.ToString().Trim(), images, schema, temperature, Math.Clamp(maxTokens, 256, 32000));
    }

    internal static JsonObject ToGeminiResponse(string json) => new()
    {
        ["candidates"] = new JsonArray(new JsonObject
        {
            ["content"] = new JsonObject { ["role"] = "model", ["parts"] = new JsonArray(new JsonObject { ["text"] = json }) },
            ["finishReason"] = "STOP",
        }),
    };
}
