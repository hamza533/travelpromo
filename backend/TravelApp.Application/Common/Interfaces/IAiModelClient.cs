using System.Text.Json.Nodes;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Common.Interfaces;

/// <summary>Which wire protocol a provider speaks.</summary>
public enum AiAdapter
{
    /// <summary>Chat completions (OpenAI and the many services that copy its API).</summary>
    OpenAiCompatible,
    Anthropic,
    Gemini,
}

/// <summary>Where and as whom to call: the agency's provider, model, address and decrypted key.</summary>
public sealed record AiModelTarget(AiProvider Provider, AiAdapter Adapter, string Model, string BaseUrl, string ApiKey);

public sealed record AiImage(string MimeType, string Base64Data);

/// <summary>
/// One structured-output request. <see cref="JsonSchema"/> is standard JSON Schema; the answer is
/// a JSON document that matches it. <see cref="Temperature"/> is a hint some providers ignore.
/// </summary>
public sealed record AiPrompt(
    string? System,
    string UserText,
    IReadOnlyList<AiImage> Images,
    JsonObject JsonSchema,
    double? Temperature,
    int MaxOutputTokens);

/// <summary>Why a provider call failed, in terms the agency can act on.</summary>
public enum AiFailure
{
    InvalidKey,
    NoAccess,
    Quota,
    Unavailable,
    UnknownModel,
    BadRequest,
    Refused,
    Unreachable,
    BadOutput,
    ImagesNotSupported,
}

/// <summary>A provider call failed. <see cref="Exception.Message"/> holds the raw detail (logs only).</summary>
public sealed class AiProviderException(AiFailure failure, string detail, Exception? inner = null) : Exception(detail, inner)
{
    public AiFailure Failure => failure;
}

/// <summary>Calls the agency's own AI model (bring your own key).</summary>
public interface IAiModelClient
{
    /// <summary>Returns the model's JSON answer as text.</summary>
    /// <exception cref="AiProviderException"/>
    Task<string> GenerateJsonAsync(AiModelTarget target, AiPrompt prompt, TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>Model ids the key can use (for the settings picker), best effort.</summary>
    /// <exception cref="AiProviderException"/>
    Task<IReadOnlyList<string>> ListModelsAsync(AiModelTarget target, CancellationToken cancellationToken);

    /// <summary>Null when the address may be called, else a plain reason (e.g. a private network address).</summary>
    string? CheckBaseUrl(string baseUrl);
}
