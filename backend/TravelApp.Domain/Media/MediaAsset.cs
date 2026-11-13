using TravelApp.Domain.Common;

namespace TravelApp.Domain.Media;

public enum MediaAssetType
{
    Photo,
    Video,
}

public enum MediaAssetStatus
{
    /// <summary>Uploaded; being normalized and tagged.</summary>
    Processing,
    /// <summary>Usable in videos.</summary>
    Ready,
    /// <summary>Processing failed; the upload can be retried or deleted.</summary>
    Failed,
}

/// <summary>
/// A photo or clip in the agency's media library. The bytes live in <see cref="MediaFile"/>s (so
/// they count toward the storage quota); this holds what makes them findable: title, the user's
/// tags, AI-suggested tags and description, and an embedding used to match them to video scenes.
/// </summary>
public sealed class MediaAsset : Entity
{
    public const int MaxTags = 20;
    public const int MaxTagLength = 30;
    public const int EmbeddingDimensions = 768;

    private MediaAsset() { }

    public Guid AgencyId { get; private set; }
    public MediaAssetType Type { get; private set; }
    public MediaAssetStatus Status { get; private set; }

    public string Title { get; private set; } = null!;
    public string OriginalFileName { get; private set; } = null!;
    /// <summary>Tags the user typed (always win over AI tags in the UI).</summary>
    public List<string> Tags { get; private set; } = [];
    public List<string> AiTags { get; private set; } = [];
    public string? AiDescription { get; private set; }
    public float[]? Embedding { get; private set; }

    /// <summary>The file videos use: the upload itself, or its normalized (H.264, ≤1080p) copy once processed.</summary>
    public Guid FileId { get; private set; }
    /// <summary>Still frame for video grids; photos are shown directly.</summary>
    public Guid? PosterFileId { get; private set; }
    public int? Width { get; private set; }
    public int? Height { get; private set; }
    public double? DurationSeconds { get; private set; }
    public string? ProcessingError { get; private set; }

    /// <summary>Made by the AI video model (labelled in the library) rather than uploaded.</summary>
    public bool IsAiGenerated { get; private set; }
    /// <summary>The campaign an AI clip was generated for; its later rounds reuse it instead of paying again.</summary>
    public Guid? GeneratedForCampaignId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    /// <summary>The one-level folder it sits in within its section (null = unfiled).</summary>
    public Guid? FolderId { get; private set; }

    /// <summary>Organizing isn't editing: the item keeps its last-updated time.</summary>
    public void MoveToFolder(Guid? folderId) => FolderId = folderId;

    /// <summary>An AI clip the renderer already normalized: ready to use straight away.</summary>
    public static MediaAsset AiGenerated(
        Guid agencyId,
        Guid campaignId,
        Guid fileId,
        Guid? posterFileId,
        string title,
        IEnumerable<string> tags,
        string prompt,
        int width,
        int height,
        double? durationSeconds,
        DateTimeOffset now)
    {
        if (width <= 0 || height <= 0) throw new DomainException("A generated clip must have a size.");
        var cleanTitle = string.IsNullOrWhiteSpace(title) ? "AI clip" : title.Trim();
        return new MediaAsset
        {
            AgencyId = agencyId,
            Type = MediaAssetType.Video,
            Status = MediaAssetStatus.Ready,
            FileId = fileId,
            PosterFileId = posterFileId,
            OriginalFileName = "ai-generated.mp4",
            Title = cleanTitle.Length > 200 ? cleanTitle[..200] : cleanTitle,
            Tags = NormalizeTags(tags.Prepend("ai generated")),
            AiDescription = string.IsNullOrWhiteSpace(prompt) ? null : prompt.Trim()[..Math.Min(prompt.Trim().Length, 500)],
            Width = width,
            Height = height,
            DurationSeconds = durationSeconds,
            IsAiGenerated = true,
            GeneratedForCampaignId = campaignId,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public static MediaAsset Upload(
        Guid agencyId,
        MediaAssetType type,
        Guid fileId,
        string originalFileName,
        string? title,
        IEnumerable<string>? tags,
        DateTimeOffset now)
    {
        var name = Path.GetFileNameWithoutExtension(originalFileName.Trim());
        return new MediaAsset
        {
            AgencyId = agencyId,
            Type = type,
            Status = MediaAssetStatus.Processing,
            FileId = fileId,
            OriginalFileName = originalFileName.Trim(),
            Title = string.IsNullOrWhiteSpace(title) ? (name.Length > 0 ? name : "Untitled") : title.Trim(),
            Tags = NormalizeTags(tags ?? []),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public bool IsReady => Status == MediaAssetStatus.Ready;

    public bool IsPortrait => Width is { } w && Height is { } h && h > w;

    /// <summary>User tags first, then AI tags not already present.</summary>
    public IReadOnlyList<string> AllTags => [.. Tags.Concat(AiTags).Distinct()];

    /// <summary>
    /// Records the processed result. Returns the id of the original file when it was replaced by a
    /// normalized copy, so the caller can delete it and free the space.
    /// </summary>
    public Guid? CompleteProcessing(Guid? normalizedFileId, Guid? posterFileId, int width, int height, double? durationSeconds, DateTimeOffset now)
    {
        if (Status != MediaAssetStatus.Processing)
            throw new DomainException("This file has already finished processing.");
        if (width <= 0 || height <= 0)
            throw new DomainException("Processed media must have a size.");

        Guid? replaced = null;
        if (normalizedFileId is { } normalized && normalized != FileId)
        {
            replaced = FileId;
            FileId = normalized;
        }
        PosterFileId = posterFileId ?? PosterFileId;
        Width = width;
        Height = height;
        DurationSeconds = Type == MediaAssetType.Video ? durationSeconds : null;
        ProcessingError = null;
        Status = MediaAssetStatus.Ready;
        UpdatedAt = now;
        return replaced;
    }

    /// <summary>AI suggestions; optional — an asset is usable without them (tag matching falls back to user tags).</summary>
    public void ApplyAiAnalysis(IEnumerable<string> aiTags, string? description, float[]? embedding, DateTimeOffset now)
    {
        if (embedding is not null && embedding.Length != EmbeddingDimensions)
            throw new DomainException("The search data for this file is incomplete. Process it again.");

        AiTags = NormalizeTags(aiTags);
        AiDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim()[..Math.Min(description.Trim().Length, 500)];
        Embedding = embedding;
        UpdatedAt = now;
    }

    public void FailProcessing(string error, DateTimeOffset now)
    {
        if (Status != MediaAssetStatus.Processing)
            throw new DomainException("This file has already finished processing.");
        Status = MediaAssetStatus.Failed;
        ProcessingError = error.Length > 1000 ? error[..1000] : error;
        UpdatedAt = now;
    }

    public void RetryProcessing(DateTimeOffset now)
    {
        if (Status != MediaAssetStatus.Failed)
            throw new DomainException("Only failed media can be processed again.");
        Status = MediaAssetStatus.Processing;
        ProcessingError = null;
        UpdatedAt = now;
    }

    public void Edit(string title, IEnumerable<string> tags, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("Give the media a title.");
        Title = title.Trim();
        Tags = NormalizeTags(tags);
        UpdatedAt = now;
    }

    /// <summary>"#Hunza Valley " → "hunza valley"; de-duplicated, capped in count and length.</summary>
    public static List<string> NormalizeTags(IEnumerable<string> tags) =>
        [.. tags
            .Select(t => string.Join(' ', t.Trim().TrimStart('#').ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)))
            .Where(t => t.Length > 0)
            .Select(t => t.Length > MaxTagLength ? t[..MaxTagLength].TrimEnd() : t)
            .Distinct()
            .Take(MaxTags)];
}
