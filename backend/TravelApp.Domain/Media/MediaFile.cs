using TravelApp.Domain.Common;

namespace TravelApp.Domain.Media;

public enum MediaKind
{
    Logo,
    Render,
    Upload,
    /// <summary>An agency's own soundtrack for Reels.</summary>
    Music,
    /// <summary>An example post that guides the AI's style.</summary>
    Sample,
    /// <summary>A photo or voice note a customer sent on WhatsApp.</summary>
    WhatsApp,
}

/// <summary>
/// A stored file owned by an agency. Every byte an agency stores is represented here, which
/// makes this table the single source of truth for storage-quota accounting.
/// </summary>
public sealed class MediaFile : Entity
{
    private MediaFile() { }

    public Guid AgencyId { get; private set; }
    public MediaKind Kind { get; private set; }
    /// <summary>Path below the media root, using forward slashes (e.g. "{agency}/logo/{id}.png").</summary>
    public string RelativePath { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public int? Width { get; private set; }
    public int? Height { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static MediaFile Create(
        Guid agencyId,
        MediaKind kind,
        string relativePath,
        string contentType,
        long sizeBytes,
        int? width,
        int? height,
        DateTimeOffset now)
    {
        if (sizeBytes < 0)
            throw new DomainException("File size can't be negative.");

        return new MediaFile
        {
            AgencyId = agencyId,
            Kind = kind,
            RelativePath = relativePath,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            Width = width,
            Height = height,
            CreatedAt = now,
        };
    }
}
