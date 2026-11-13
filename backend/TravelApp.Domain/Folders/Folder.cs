using TravelApp.Domain.Common;

namespace TravelApp.Domain.Folders;

/// <summary>Which list a folder organizes: the tour catalog, the media library, or saved posts.</summary>
public enum FolderSection
{
    Tours,
    Media,
    Posts,
}

/// <summary>
/// A one-level folder in one section. Items point at it (Tour/MediaAsset/Post.FolderId); deleting
/// the folder un-files them, it never deletes them.
/// </summary>
public sealed class Folder : Entity
{
    public const int MaxNameLength = 80;

    private Folder() { }

    public Guid AgencyId { get; private set; }
    public FolderSection Section { get; private set; }
    public string Name { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    public static Folder Create(Guid agencyId, FolderSection section, string name, DateTimeOffset now)
    {
        if (!Enum.IsDefined(section)) throw new DomainException("Unknown folder section.");
        var folder = new Folder { AgencyId = agencyId, Section = section, CreatedAt = now };
        folder.Rename(name, now);
        return folder;
    }

    public void Rename(string name, DateTimeOffset now)
    {
        Name = CleanName(name);
        UpdatedAt = now;
    }

    public static string CleanName(string? name)
    {
        var clean = string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length == 0) throw new DomainException("Give the folder a name.");
        if (clean.Length > MaxNameLength) throw new DomainException($"Keep folder names under {MaxNameLength} characters.");
        return clean;
    }
}
