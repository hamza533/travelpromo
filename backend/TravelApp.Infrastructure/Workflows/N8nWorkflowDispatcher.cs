using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Infrastructure.Security;

namespace TravelApp.Infrastructure.Workflows;

/// <summary>Triggers n8n workflows through their Webhook nodes with HMAC-signed JSON.</summary>
internal sealed class N8nWorkflowDispatcher(
    HttpClient http,
    IOptions<N8nOptions> options,
    WebhookSignature signature,
    ILogger<N8nWorkflowDispatcher> logger) : IWorkflowDispatcher
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private TimeSpan DispatchTimeout => TimeSpan.FromSeconds(options.Value.TimeoutSeconds);

    public Task DispatchGenerationAsync(GenerationWorkflowRequest request, CancellationToken cancellationToken) =>
        PostAsync(options.Value.GenerateWebhookPath, request, cancellationToken);

    public Task DispatchRenderDraftsAsync(RenderDraftsWorkflowRequest request, CancellationToken cancellationToken) =>
        PostAsync(options.Value.RenderDraftsWebhookPath, request, cancellationToken);

    public Task DispatchPublishAsync(PublishWorkflowRequest request, CancellationToken cancellationToken) =>
        PostAsync(options.Value.PublishWebhookPath, request, cancellationToken);

    public Task DispatchMediaProcessingAsync(MediaProcessingWorkflowRequest request, CancellationToken cancellationToken) =>
        PostAsync(options.Value.MediaWebhookPath, request, cancellationToken);

    public Task DispatchSampleAnalysisAsync(SampleAnalysisWorkflowRequest request, CancellationToken cancellationToken) =>
        PostAsync(options.Value.SampleWebhookPath, request, cancellationToken);

    public async Task<TourDraft> DraftTourAsync(TourDraftWorkflowRequest request, CancellationToken cancellationToken)
    {
        // Gemini (plus a fallback model) answers within the request, so allow far longer than a dispatch.
        using var response = await SendAsync(options.Value.DraftTourWebhookPath, request, TimeSpan.FromSeconds(options.Value.DraftTimeoutSeconds), cancellationToken);
        if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            var problem = await response.Content.ReadFromJsonAsync<DraftError>(Json, cancellationToken);
            logger.LogWarning("Tour draft failed in n8n: {Detail}", problem?.Detail);
            throw new UpstreamServiceException(FriendlyErrors.For(problem?.Error, ErrorArea.TourDraft) ?? FriendlyErrors.Fallback(ErrorArea.TourDraft));
        }
        EnsureSuccess(response, options.Value.DraftTourWebhookPath);
        var body = await response.Content.ReadFromJsonAsync<DraftResponse>(Json, cancellationToken);
        return body?.Draft ?? throw new UpstreamServiceException("The AI returned an empty draft.");
    }

    private sealed record DraftResponse(TourDraft? Draft);
    private sealed record DraftError(string? Error, string? Detail);

    private async Task PostAsync<T>(string path, T payload, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(path, payload, DispatchTimeout, cancellationToken);
        EnsureSuccess(response, path);
        logger.LogInformation("Dispatched n8n webhook {Path}", path);
    }

    private async Task<HttpResponseMessage> SendAsync<T>(string path, T payload, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // Sign the exact bytes on the wire so n8n can verify against the raw request body.
        var body = JsonSerializer.SerializeToUtf8Bytes(payload, Json);
        var (timestamp, sig) = signature.Sign(body);

        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Add(WebhookSignature.TimestampHeader, timestamp);
        request.Headers.Add(WebhookSignature.SignatureHeader, sig);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        try
        {
            return await http.SendAsync(request, timeoutCts.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new UpstreamServiceException(
                ex is OperationCanceledException ? "This took too long to start. Please try again in a moment." : "This couldn't be started right now. Please try again in a moment.", ex);
        }
    }

    private void EnsureSuccess(HttpResponseMessage response, string path)
    {
        if (response.IsSuccessStatusCode) return;
        // n8n answers 404 for a webhook whose workflow isn't active (or was never imported).
        // The details are for the operator's logs; the user gets a plain message.
        var hint = response.StatusCode == HttpStatusCode.NotFound ? " Is the workflow imported and active?" : string.Empty;
        logger.LogWarning("n8n rejected {Path} with HTTP {Status}.{Hint}", path, (int)response.StatusCode, hint);
        throw new UpstreamServiceException("This couldn't be started right now. Please try again in a moment.");
    }
}
