using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Infrastructure.Ai;

/// <summary>
/// Claude, through Anthropic's official SDK. Structured JSON comes from structured outputs
/// (<c>output_config.format</c>): current models reject forced tool calls and sampling settings, so
/// neither is sent. Thinking is left at the model's default; the agency picked the model and pays
/// for it, so no other model is ever substituted. Because current Claude models think before
/// answering and thinking shares <c>max_tokens</c> with the answer, the budget is never below
/// <see cref="MinOutputTokens"/> (still under the non-streaming size the SDK recommends).
/// </summary>
internal sealed class AnthropicAdapter
{
    private const int MinOutputTokens = 16000;

    private static AnthropicClient Client(AiModelTarget target) => new() { ApiKey = target.ApiKey, MaxRetries = 1 };

    public async Task<string> GenerateJsonAsync(AiModelTarget target, AiPrompt prompt, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var content = new List<ContentBlockParam>();
        foreach (var image in prompt.Images)
            content.Add(new ImageBlockParam { Source = new Base64ImageSource { Data = image.Base64Data, MediaType = ImageMediaType(image.MimeType) } });
        content.Add(new TextBlockParam { Text = prompt.UserText });

        var parameters = new MessageCreateParams
        {
            Model = target.Model,
            MaxTokens = Math.Max(prompt.MaxOutputTokens, MinOutputTokens),
            Messages = [new UserMessageParam { Content = content }],
            OutputConfig = new OutputConfig
            {
                Format = new JsonOutputFormat
                {
                    Schema = prompt.JsonSchema.ToDictionary(p => p.Key, p => JsonSerializer.SerializeToElement(p.Value)),
                },
            },
        };
        if (prompt.System is { Length: > 0 } system) parameters = parameters with { System = system };

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        Message message;
        try
        {
            using var client = Client(target);
            message = await client.Messages.Create(parameters, cts.Token);
        }
        catch (Exception ex) when (Classify(ex, cancellationToken) is { } failure)
        {
            throw failure;
        }

        if (message.StopReason == "refusal") throw new AiProviderException(AiFailure.Refused, "Refused by the model.");
        if (message.StopReason == "max_tokens") throw new AiProviderException(AiFailure.BadOutput, "The answer was cut off (output limit).");
        var text = string.Concat(message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        return AiHttp.CleanJson(text);
    }

    public async Task<IReadOnlyList<string>> ListModelsAsync(AiModelTarget target, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var client = Client(target);
            var page = await client.Models.List(cancellationToken: cts.Token);
            return [.. page.Items.Select(m => m.ID).Order(StringComparer.Ordinal)];
        }
        catch (Exception ex) when (Classify(ex, cancellationToken) is { } failure)
        {
            throw failure;
        }
    }

    private static string ImageMediaType(string mime) => mime.ToLowerInvariant() switch
    {
        "image/png" => "image/png",
        "image/gif" => "image/gif",
        "image/webp" => "image/webp",
        _ => "image/jpeg",
    };

    /// <summary>The SDK's typed errors, most specific first, mapped to what the agency can fix.</summary>
    private static AiProviderException? Classify(Exception ex, CancellationToken callerToken) => ex switch
    {
        AnthropicUnauthorizedException => new(AiFailure.InvalidKey, ex.Message, ex),
        AnthropicForbiddenException => new(AiFailure.NoAccess, ex.Message, ex),
        AnthropicNotFoundException => new(AiFailure.UnknownModel, ex.Message, ex),
        AnthropicRateLimitException => new(ex.Message.Contains("credit", StringComparison.OrdinalIgnoreCase) ? AiFailure.Quota : AiFailure.Unavailable, ex.Message, ex),
        AnthropicBadRequestException when ex.Message.Contains("credit balance", StringComparison.OrdinalIgnoreCase) => new(AiFailure.Quota, ex.Message, ex),
        AnthropicBadRequestException when ex.Message.Contains("model", StringComparison.OrdinalIgnoreCase) && ex.Message.Contains("not", StringComparison.OrdinalIgnoreCase) => new(AiFailure.UnknownModel, ex.Message, ex),
        AnthropicBadRequestException or AnthropicUnprocessableEntityException => new(AiFailure.BadRequest, ex.Message, ex),
        Anthropic5xxException or AnthropicOverloadedException or AnthropicServiceUnavailableException => new(AiFailure.Unavailable, ex.Message, ex),
        AnthropicIOException => new(AiFailure.Unreachable, ex.Message, ex),
        OperationCanceledException when !callerToken.IsCancellationRequested => new(AiFailure.Unavailable, "Timed out.", ex),
        AnthropicApiException => new(AiFailure.BadRequest, ex.Message, ex),
        _ => null,
    };
}
