using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using TravelApp.Infrastructure.Media;

namespace TravelApp.Api.Services;

public static class MediaFilesExtensions
{
    /// <summary>
    /// Serves agency media at /media/** straight from the media volume. The static-file middleware
    /// handles Range requests (needed for video seeking and Meta's fetchers) and ETags. Files are
    /// public by design — Meta downloads them — and protected by unguessable names.
    /// </summary>
    public static WebApplication UseMediaFiles(this WebApplication app)
    {
        var root = app.Services.GetRequiredService<IOptions<MediaOptions>>().Value.RootPath;
        Directory.CreateDirectory(root);

        // The renderer (an unprivileged user in another container) writes renders/{agency}/… into
        // this shared volume; everything else stays owned by the API.
        var renders = Path.Combine(root, "renders");
        Directory.CreateDirectory(renders);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(renders,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute);
        }

        // Customers' WhatsApp photos and voice notes are personal data: never served here. Team
        // members get them through the signed-in /api/whatsapp/media/{messageId} route instead.
        app.Use(async (context, next) =>
        {
            var segments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments is { Length: >= 3 } && segments[0] == "media"
                && string.Equals(segments[2], nameof(TravelApp.Domain.Media.MediaKind.WhatsApp), StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            await next(context);
        });

        app.UseStaticFiles(new StaticFileOptions
        {
            RequestPath = "/media",
            FileProvider = new PhysicalFileProvider(root),
            ServeUnknownFileTypes = false,
            OnPrepareResponse = context =>
            {
                var headers = context.Context.Response.Headers;
                // Names never change content (a new upload gets a new name), so cache aggressively.
                headers[HeaderNames.CacheControl] = "public, max-age=31536000, immutable";
                // The Remotion Player and the review UI load these cross-origin.
                headers[HeaderNames.AccessControlAllowOrigin] = "*";
                headers[HeaderNames.XContentTypeOptions] = "nosniff";
            },
        });
        return app;
    }
}
