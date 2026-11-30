using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.AccessKeys;
using TravelApp.Infrastructure.Identity;
using TravelApp.Infrastructure.Security;

namespace TravelApp.Api.Authorization;

/// <summary>Endpoint metadata: connected tools may call this endpoint when their key has <see cref="Scope"/>.</summary>
public sealed record AllowAccessKeysMetadata(AccessScopes Scope);

public static class AccessKeyEndpointExtensions
{
    /// <summary>
    /// Opens an endpoint (or group) to personal access keys with this scope. Everything not marked
    /// stays closed to keys: team, AI model, WhatsApp, Meta connections, account and settings changes.
    /// </summary>
    public static TBuilder AllowAccessKeys<TBuilder>(this TBuilder builder, AccessScopes scope) where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new AllowAccessKeysMetadata(scope));

    public static bool IsAccessKey(this ClaimsPrincipal user) =>
        user.FindFirstValue(AppClaimTypes.AuthMethod) == AccessKeyAuthentication.AuthMethodKey;
}

/// <summary>
/// Everything connected tools may call, in one reviewable place (method + route under /api), and the
/// scopes that open it (any one of them). Not listed = closed to access keys.
/// </summary>
public static class AccessKeyRoutes
{
    private const AccessScopes Read = AccessScopes.Read;
    private const AccessScopes Drafts = AccessScopes.Drafts;
    private const AccessScopes Schedule = AccessScopes.Schedule | AccessScopes.Publish;

    public static readonly IReadOnlyDictionary<string, AccessScopes> Allowed = new Dictionary<string, AccessScopes>(StringComparer.OrdinalIgnoreCase)
    {
        // Who's calling, the agency, brand and storage.
        ["GET /access-keys/current"] = Read,
        ["GET /settings"] = Read,
        ["GET /settings/storage"] = Read,
        ["GET /brand-kit"] = Read,
        ["GET /samples"] = Read,
        // Tours.
        ["GET /tours"] = Read,
        ["GET /tours/{id:guid}"] = Read,
        ["POST /tours"] = Drafts,
        ["PUT /tours/{id:guid}"] = Drafts,
        // Media library, music, folders.
        ["GET /media"] = Read,
        ["GET /media/tags"] = Read,
        ["POST /media"] = Drafts,
        ["PUT /media/{id:guid}"] = Drafts,
        ["GET /music"] = Read,
        ["POST /music"] = Drafts,
        ["GET /folders"] = Read,
        ["POST /folders"] = Drafts,
        ["POST /folders/move"] = Drafts,
        // Making drafts.
        ["GET /campaigns"] = Read,
        ["GET /campaigns/{id:guid}"] = Read,
        ["POST /campaigns"] = Drafts,
        ["POST /campaigns/from-copy"] = Drafts,
        ["POST /campaigns/{id:guid}/revisions"] = Drafts,
        ["POST /campaigns/{id:guid}/retry"] = Drafts,
        ["GET /posts"] = Read,
        ["GET /posts/{id:guid}"] = Read,
        ["PUT /posts/{id:guid}"] = Drafts,
        ["POST /posts/save"] = Drafts,
        // Scheduling and publishing (the handler also checks "now" needs Publish; ads are refused).
        ["GET /meta-accounts"] = Schedule,
        ["GET /publications"] = Read,
        ["POST /posts/{id:guid}/publications"] = Schedule,
        ["PATCH /publications/{id:guid}"] = Schedule,
        ["POST /publications/{id:guid}/cancel"] = Schedule,
    };

    /// <summary>The scopes that open this request's endpoint, or null when keys may not call it.</summary>
    public static AccessScopes? For(HttpContext http)
    {
        var endpoint = http.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<AllowAccessKeysMetadata>() is { } meta) return meta.Scope;
        var path = RouteOf(http);
        return path is not null && Allowed.TryGetValue($"{http.Request.Method} {path}", out var scopes) ? scopes : null;
    }

    /// <summary>The matched endpoint's route under /api (e.g. "/media", "/tours/{id:guid}"), or null.</summary>
    public static string? RouteOf(HttpContext http)
    {
        if (http.GetEndpoint() is not RouteEndpoint route || route.RoutePattern.RawText is not { } pattern) return null;
        var path = "/" + pattern.Trim('/');
        return path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) ? path[4..] : path;
    }
}

/// <summary>Added to every policy: a request signed with an access key must hit an endpoint opened to its scopes.</summary>
internal sealed record AccessKeyRequirement : IAuthorizationRequirement
{
    public static readonly AccessKeyRequirement Instance = new();
}

internal sealed class AccessKeyRequirementHandler(IHttpContextAccessor accessor) : AuthorizationHandler<AccessKeyRequirement>
{
    /// <summary>The only endpoints an upload pass (browser → API direct uploads) may call.</summary>
    public static readonly IReadOnlySet<string> UploadRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "POST /media", "POST /music", "POST /samples", "POST /settings/logo",
    };

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AccessKeyRequirement requirement)
    {
        if (context.User.FindFirstValue(AppClaimTypes.AuthMethod) == UploadPass.AuthMethod)
        {
            var request = accessor.HttpContext;
            if (request is not null && UploadRoutes.Contains($"{request.Request.Method} {AccessKeyRoutes.RouteOf(request)}"))
                context.Succeed(requirement);
            else if (request is not null)
                request.Items["team-denied"] = "This upload link only works for uploading files.";
            return Task.CompletedTask;
        }

        if (!context.User.IsAccessKey())
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var http = accessor.HttpContext;
        if (http is null) return Task.CompletedTask;
        var allowed = AccessKeyRoutes.For(http);
        var scopes = int.TryParse(context.User.FindFirstValue(AppClaimTypes.Scopes), out var s) ? (AccessScopes)s : AccessScopes.None;
        if (allowed is { } needed && needed != AccessScopes.None && (scopes & needed) != AccessScopes.None)
        {
            context.Succeed(requirement);
        }
        else
        {
            http.Items["team-denied"] = allowed switch
            {
                null => "Connected tools can't do this. Use the TravelPromo app.",
                AccessScopes.Drafts => "This access key is read-only. Create a key that may make drafts.",
                _ when allowed.Value.HasFlag(AccessScopes.Schedule) => "This access key may not schedule or publish posts.",
                _ => "This access key doesn't allow that.",
            };
        }
        return Task.CompletedTask;
    }
}

/// <summary>Logs what connected tools change (writes only), for Settings → Connected tools.</summary>
internal sealed class AccessKeyActivityMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IApplicationDbContext db, TimeProvider time, ILogger<AccessKeyActivityMiddleware> logger)
    {
        await next(context);

        if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || !context.User.IsAccessKey()) return;
        if (context.Response.StatusCode is < 200 or >= 500) return;
        if (!Guid.TryParse(context.User.FindFirstValue(AppClaimTypes.AccessKeyId), out var keyId)
            || !Guid.TryParse(context.User.FindFirstValue(AppClaimTypes.AgencyId), out var agencyId)) return;

        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? context.Request.Path.Value ?? "?";
        Guid? target = context.Request.RouteValues.TryGetValue("id", out var raw) && Guid.TryParse(raw?.ToString(), out var id) ? id : null;
        try
        {
            db.AccessKeyActivities.Add(AccessKeyActivity.Record(agencyId, keyId, $"{context.Request.Method} /{route.TrimStart('/')}", target,
                context.Response.StatusCode, time.GetUtcNow()));
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Recording a connected-tool action failed");
        }
    }
}

public static class AccessKeyRateLimits
{
    public const int RequestsPerMinute = 120;
    public const int UploadsPerMinute = 30;

    /// <summary>Per-key limits for connected tools (the app's own users aren't limited here).</summary>
    public static IServiceCollection AddAccessKeyRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.User.FindFirstValue(AppClaimTypes.AccessKeyId) is { } key
                        ? RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                            { PermitLimit = RequestsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
                        : RateLimitPartition.GetNoLimiter("app")),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.User.FindFirstValue(AppClaimTypes.AccessKeyId) is { } key && HttpMethods.IsPost(context.Request.Method)
                    && (context.Request.Path.StartsWithSegments("/api/media") || context.Request.Path.StartsWithSegments("/api/music"))
                        ? RateLimitPartition.GetFixedWindowLimiter($"{key}:upload", _ => new FixedWindowRateLimiterOptions
                            { PermitLimit = UploadsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
                        : RateLimitPartition.GetNoLimiter("app")));
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.ContentType = "application/problem+json";
                await context.HttpContext.Response.WriteAsync(
                    """{"title":"Too many requests","status":429,"detail":"This access key is sending too many requests. Wait a minute and try again."}""", ct);
            };
        });
}
