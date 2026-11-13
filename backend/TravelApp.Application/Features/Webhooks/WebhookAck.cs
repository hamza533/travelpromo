namespace TravelApp.Application.Features.Webhooks;

/// <summary>
/// Webhook handlers always answer 200 for well-formed, signed requests — including stale or
/// duplicate deliveries, which are acknowledged as "ignored" so n8n doesn't retry them.
/// </summary>
public sealed record WebhookAck(string Result, string? Reason = null)
{
    public static WebhookAck Accepted() => new("accepted");
    public static WebhookAck Ignored(string reason) => new("ignored", reason);
}
