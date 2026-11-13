using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Infrastructure.Ai;

/// <summary>Routes each call to the adapter for the provider's protocol; guards custom addresses.</summary>
internal sealed class AiModelClient(IHttpClientFactory httpClients, IOptions<AiOptions> options) : IAiModelClient
{
    public const string HttpClientName = "ai-models";

    private HttpClient Http => httpClients.CreateClient(HttpClientName);

    public Task<string> GenerateJsonAsync(AiModelTarget target, AiPrompt prompt, TimeSpan timeout, CancellationToken cancellationToken)
    {
        Guard(target);
        return target.Adapter switch
        {
            AiAdapter.Anthropic => new AnthropicAdapter().GenerateJsonAsync(target, prompt, timeout, cancellationToken),
            AiAdapter.Gemini => new GeminiAdapter(Http).GenerateJsonAsync(target, prompt, timeout, cancellationToken),
            _ => new OpenAiCompatibleAdapter(Http).GenerateJsonAsync(target, prompt, timeout, cancellationToken),
        };
    }

    public Task<IReadOnlyList<string>> ListModelsAsync(AiModelTarget target, CancellationToken cancellationToken)
    {
        Guard(target);
        return target.Adapter switch
        {
            AiAdapter.Anthropic => new AnthropicAdapter().ListModelsAsync(target, cancellationToken),
            AiAdapter.Gemini => new GeminiAdapter(Http).ListModelsAsync(target, cancellationToken),
            _ => new OpenAiCompatibleAdapter(Http).ListModelsAsync(target, cancellationToken),
        };
    }

    public string? CheckBaseUrl(string baseUrl) => AiEndpointGuard.Problem(baseUrl, options.Value.AllowPrivateEndpoints);

    private void Guard(AiModelTarget target)
    {
        if (CheckBaseUrl(target.BaseUrl) is { } problem) throw new AiProviderException(AiFailure.Unreachable, problem);
    }
}
