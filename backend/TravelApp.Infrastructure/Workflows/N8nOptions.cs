using System.ComponentModel.DataAnnotations;

namespace TravelApp.Infrastructure.Workflows;

public sealed class N8nOptions
{
    public const string SectionName = "N8n";

    [Required] public Uri BaseUrl { get; init; } = null!;
    [Required] public string GenerateWebhookPath { get; init; } = "/webhook/generate-tour-promo";
    [Required] public string RenderDraftsWebhookPath { get; init; } = "/webhook/render-drafts";
    [Required] public string PublishWebhookPath { get; init; } = "/webhook/publish-to-meta";
    [Required] public string MediaWebhookPath { get; init; } = "/webhook/process-media";
    [Required] public string DraftTourWebhookPath { get; init; } = "/webhook/draft-tour";
    [Required] public string SampleWebhookPath { get; init; } = "/webhook/analyze-sample";
    /// <summary>Synchronous AI drafting waits for Gemini (and its fallback model).</summary>
    [Range(10, 300)] public int DraftTimeoutSeconds { get; init; } = 100; // > 2 × the workflow's 40 s Gemini timeout
    /// <summary>Shared secret for HMAC-signing webhooks in both directions.</summary>
    [Required, MinLength(32)] public string HmacSecret { get; init; } = null!;
    [Range(1, 120)] public int TimeoutSeconds { get; init; } = 15;
}
