using TravelApp.Domain.Media;

namespace TravelApp.Application.Common.Interfaces;

public sealed record StoredFile(string RelativePath, long SizeBytes);

/// <summary>Binary storage for agency media (logos, renders). Paths are relative to the media root.</summary>
public interface IMediaStorage
{
    Task<StoredFile> SaveAsync(Guid agencyId, MediaKind kind, Stream content, string extension, CancellationToken cancellationToken);

    /// <summary>Deletes the file if it exists (idempotent).</summary>
    Task DeleteAsync(string relativePath, CancellationToken cancellationToken);

    /// <summary>Size of a file written by another service (the renderer); null if it doesn't exist.</summary>
    Task<long?> GetSizeAsync(string relativePath, CancellationToken cancellationToken);

    /// <summary>Opens a stored file for reading (files that aren't served publicly, e.g. customer voice notes); null if missing.</summary>
    Stream? OpenRead(string relativePath);

    /// <summary>Internet-reachable URL, for Meta (publishing) and the workflows. Never shown in the app.</summary>
    string GetPublicUrl(string relativePath);

    /// <summary>URL the app's own pages load the file from (thumbnails, previews, logos).</summary>
    string GetAppUrl(string relativePath);
}
