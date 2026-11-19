using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Media;

namespace TravelApp.Infrastructure.Media;

public sealed class MediaOptions
{
    public const string SectionName = "Media";

    /// <summary>Directory holding all agency files (a Docker volume shared with the renderer).</summary>
    [Required] public string RootPath { get; init; } = "/data/media";

    /// <summary>
    /// Internet-reachable origin of the API: what Meta (publishing) and the workflows fetch files from,
    /// at {PublicBaseUrl}/media/{relativePath}. Locally this is a tunnel, which may be down or change.
    /// </summary>
    [Required] public Uri PublicBaseUrl { get; init; } = null!;

    /// <summary>
    /// Origin the app's own pages load files from. Empty means <see cref="PublicBaseUrl"/> (production,
    /// where both are the same domain); in local development it stays http://localhost:5000 so the
    /// app keeps working whatever the tunnel does.
    /// </summary>
    public string? AppBaseUrl { get; init; }
}

/// <summary>
/// Stores files on the local disk under {root}/{agencyId}/{kind}/{random}.{ext}. Random v4 names
/// make URLs unguessable even though they're served without authentication (Meta must fetch them).
/// </summary>
internal sealed class LocalDiskMediaStorage(IOptions<MediaOptions> options) : IMediaStorage
{
    private readonly string _root = Path.GetFullPath(options.Value.RootPath);
    private readonly Uri _appBase = Uri.TryCreate(options.Value.AppBaseUrl, UriKind.Absolute, out var app) ? app : options.Value.PublicBaseUrl;

    public async Task<StoredFile> SaveAsync(Guid agencyId, MediaKind kind, Stream content, string extension, CancellationToken cancellationToken)
    {
        var relativePath = $"{agencyId:N}/{kind.ToString().ToLowerInvariant()}/{Guid.NewGuid():N}.{extension.TrimStart('.').ToLowerInvariant()}";
        var fullPath = ToFullPath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using (var file = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            await content.CopyToAsync(file, cancellationToken);

        return new StoredFile(relativePath, new FileInfo(fullPath).Length);
    }

    public Task DeleteAsync(string relativePath, CancellationToken cancellationToken)
    {
        var fullPath = ToFullPath(relativePath);
        if (File.Exists(fullPath)) File.Delete(fullPath);
        return Task.CompletedTask;
    }

    public Task<long?> GetSizeAsync(string relativePath, CancellationToken cancellationToken)
    {
        var info = new FileInfo(ToFullPath(relativePath));
        return Task.FromResult(info.Exists ? info.Length : (long?)null);
    }

    public Stream? OpenRead(string relativePath)
    {
        var fullPath = ToFullPath(relativePath);
        return File.Exists(fullPath) ? new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null;
    }

    public string GetPublicUrl(string relativePath) =>
        new Uri(options.Value.PublicBaseUrl, $"/media/{relativePath}").ToString();

    public string GetAppUrl(string relativePath) => new Uri(_appBase, $"/media/{relativePath}").ToString();

    private string ToFullPath(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_root, relativePath));
        // Paths come from our own database, but never let one escape the media root.
        if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException($"Media path '{relativePath}' resolves outside the media root.");
        return fullPath;
    }
}
