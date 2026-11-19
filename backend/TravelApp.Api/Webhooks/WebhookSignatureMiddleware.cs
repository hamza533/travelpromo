using TravelApp.Infrastructure.Security;

namespace TravelApp.Api.Webhooks;

/// <summary>Endpoint metadata marking routes that only accept HMAC-signed n8n callbacks.</summary>
public sealed class RequireWebhookSignatureMetadata;

/// <summary>Endpoint metadata marking routes that only accept callbacks signed by Meta (X-Hub-Signature-256).</summary>
public sealed class RequireMetaSignatureMetadata;

public static class WebhookSignatureExtensions
{
    public static TBuilder RequireWebhookSignature<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new RequireWebhookSignatureMetadata());

    public static TBuilder RequireMetaSignature<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new RequireMetaSignatureMetadata());
}

/// <summary>
/// Verifies the signature against the raw body before model binding runs. (An endpoint filter
/// would be too late: by then the body has already been consumed and re-serialization isn't byte-exact.)
/// </summary>
internal sealed class WebhookSignatureMiddleware(RequestDelegate next)
{
    private const long MaxBodyBytes = 1024 * 1024;

    public async Task InvokeAsync(HttpContext context, WebhookSignature signature, MetaWebhookSignature metaSignature)
    {
        var metadata = context.GetEndpoint()?.Metadata;
        var n8n = metadata?.GetMetadata<RequireWebhookSignatureMetadata>() is not null;
        var meta = metadata?.GetMetadata<RequireMetaSignatureMetadata>() is not null;
        if (!n8n && !meta)
        {
            await next(context);
            return;
        }

        if (context.Request.ContentLength > MaxBodyBytes)
        {
            await Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Payload too large").ExecuteAsync(context);
            return;
        }

        context.Request.EnableBuffering();
        using var buffer = new MemoryStream();
        await context.Request.Body.CopyToAsync(buffer, context.RequestAborted);
        context.Request.Body.Position = 0;
        if (buffer.Length > MaxBodyBytes)
        {
            await Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Payload too large").ExecuteAsync(context);
            return;
        }

        var valid = meta
            ? metaSignature.Verify(context.Request.Headers[MetaWebhookSignature.SignatureHeader].ToString(), buffer.ToArray())
            : signature.Verify(
                context.Request.Headers[WebhookSignature.TimestampHeader].ToString(),
                context.Request.Headers[WebhookSignature.SignatureHeader].ToString(),
                buffer.ToArray());

        if (!valid)
        {
            await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid webhook signature").ExecuteAsync(context);
            return;
        }

        await next(context);
    }
}
