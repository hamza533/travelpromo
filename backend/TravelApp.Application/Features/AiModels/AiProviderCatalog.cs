using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Agencies;

namespace TravelApp.Application.Features.AiModels;

/// <summary>
/// The providers offered in Settings → AI model. Suggested models are a starting point (checked
/// Nov 2026); the settings page also loads the live list from the provider with the agency's key,
/// and any model name can be typed in.
/// </summary>
public sealed record AiProviderInfo(
    AiProvider Id,
    string Name,
    AiAdapter Adapter,
    string? DefaultBaseUrl,
    bool NeedsBaseUrl,
    bool UnderstandsImages,
    IReadOnlyList<string> SuggestedModels,
    string? KeyHelpUrl);

public static class AiProviderCatalog
{
    public static readonly IReadOnlyList<AiProviderInfo> All =
    [
        new(AiProvider.OpenAI, "OpenAI (ChatGPT)", AiAdapter.OpenAiCompatible, "https://api.openai.com/v1", false, true,
            ["gpt-5.4-mini", "gpt-5.4", "gpt-5.4-nano"], "https://platform.openai.com/api-keys"),
        new(AiProvider.Anthropic, "Anthropic (Claude)", AiAdapter.Anthropic, "https://api.anthropic.com", false, true,
            ["claude-opus-5-5", "claude-sonnet-5-5", "claude-haiku-5-5"], "https://platform.claude.com/settings/keys"),
        new(AiProvider.Gemini, "Google Gemini (your own key)", AiAdapter.Gemini, "https://generativelanguage.googleapis.com", false, true,
            ["gemini-flash-latest", "gemini-flash-lite-latest", "gemini-pro-latest"], "https://aistudio.google.com/apikey"),
        new(AiProvider.Mistral, "Mistral", AiAdapter.OpenAiCompatible, "https://api.mistral.ai/v1", false, true,
            ["mistral-large-latest", "mistral-medium-latest", "mistral-small-latest"], "https://console.mistral.ai/api-keys"),
        new(AiProvider.DeepSeek, "DeepSeek", AiAdapter.OpenAiCompatible, "https://api.deepseek.com/v1", false, false,
            ["deepseek-chat"], "https://platform.deepseek.com/api_keys"),
        new(AiProvider.XAi, "xAI (Grok)", AiAdapter.OpenAiCompatible, "https://api.x.ai/v1", false, true,
            [], "https://console.x.ai"),
        new(AiProvider.OpenRouter, "OpenRouter (many models, one key)", AiAdapter.OpenAiCompatible, "https://openrouter.ai/api/v1", false, true,
            [], "https://openrouter.ai/keys"),
        new(AiProvider.Groq, "Groq", AiAdapter.OpenAiCompatible, "https://api.groq.com/openai/v1", false, false,
            ["llama-3.3-70b-versatile", "openai/gpt-oss-120b"], "https://console.groq.com/keys"),
        new(AiProvider.Custom, "Other (compatible with OpenAI's API)", AiAdapter.OpenAiCompatible, null, true, true,
            [], null),
    ];

    public static AiProviderInfo Get(AiProvider provider) => All.Single(p => p.Id == provider);

    public static AiModelTarget Target(AiProvider provider, string model, string? baseUrl, string apiKey)
    {
        var info = Get(provider);
        return new AiModelTarget(provider, info.Adapter, model.Trim(), (info.NeedsBaseUrl ? baseUrl : info.DefaultBaseUrl)!.TrimEnd('/'), apiKey.Trim());
    }
}
