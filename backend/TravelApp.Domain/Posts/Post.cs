using TravelApp.Domain.Campaigns;
using TravelApp.Domain.Common;

namespace TravelApp.Domain.Posts;

/// <summary>Social formats the studio produces (Facebook + Instagram; see the content-studio plan).</summary>
public enum PostFormat
{
    /// <summary>9:16 MP4 — Reels on Instagram and Facebook.</summary>
    Reel,
    /// <summary>4:5 JPEG feed post.</summary>
    ImagePost,
    /// <summary>3–5 swipeable 4:5 JPEG slides.</summary>
    Carousel,
    /// <summary>9:16 JPEG story (no caption).</summary>
    Story,
}

public enum PostStatus
{
    /// <summary>Generated, waiting for the user's review; not in the library yet.</summary>
    Draft,
    /// <summary>Kept in the library; can be published or scheduled at any time.</summary>
    Saved,
}

/// <summary>Who wrote a post: the app's AI, or a connected tool (Claude, Cursor, Codex…).</summary>
public enum PostOrigin
{
    Generated,
    ConnectedTool,
}

public enum PostAssetRole
{
    Video,
    Image,
    Thumbnail,
}

/// <summary>
/// One file of a post. New assets point at a <see cref="Media.MediaFile"/> (counted toward the
/// storage quota); posts migrated from before media storage existed keep their original URL.
/// </summary>
public sealed record PostAsset(PostAssetRole Role, int Order, Guid? MediaFileId, string? ExternalUrl);

/// <summary>Generated content for one format + creative concept, kept in the agency's library.</summary>
public sealed class Post : Entity
{
    private readonly List<PostAsset> _assets = [];

    private Post() { }

    public Guid AgencyId { get; private set; }
    public Guid CampaignId { get; private set; }
    public int GenerationRound { get; private set; }
    public PostFormat Format { get; private set; }
    public VideoConcept Concept { get; private set; }

    /// <summary>Hook / headline shown on the media.</summary>
    public string Headline { get; private set; } = null!;
    public string Caption { get; private set; } = null!;
    public List<string> Hashtags { get; private set; } = [];
    public List<string> SearchKeywords { get; private set; } = [];
    /// <summary>LLM-estimated engagement score, 0–100.</summary>
    public decimal AiScore { get; private set; }
    public string? AiRationale { get; private set; }
    public int? DurationSeconds { get; private set; }

    public PostOrigin Origin { get; private set; }
    /// <summary>The connected tool that wrote it (e.g. "Claude"), when <see cref="Origin"/> is ConnectedTool.</summary>
    public string? OriginToolName { get; private set; }

    public PostStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? SavedAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    /// <summary>The one-level folder it sits in within its section (null = unfiled).</summary>
    public Guid? FolderId { get; private set; }

    /// <summary>Organizing isn't editing: the item keeps its last-updated time.</summary>
    public void MoveToFolder(Guid? folderId) => FolderId = folderId;

    public IReadOnlyList<PostAsset> Assets => _assets;

    public static Post CreateDraft(
        Guid agencyId,
        Guid campaignId,
        int generationRound,
        PostFormat format,
        VideoConcept concept,
        string headline,
        string caption,
        IEnumerable<string> hashtags,
        IEnumerable<string> searchKeywords,
        decimal aiScore,
        string? aiRationale,
        int? durationSeconds,
        IEnumerable<PostAsset> assets,
        DateTimeOffset now,
        string? connectedToolName = null)
    {
        var post = new Post
        {
            Origin = connectedToolName is null ? PostOrigin.Generated : PostOrigin.ConnectedTool,
            OriginToolName = connectedToolName,
            AgencyId = agencyId,
            CampaignId = campaignId,
            GenerationRound = generationRound,
            Format = format,
            Concept = concept,
            Headline = headline.Trim(),
            Caption = caption.Trim(),
            Hashtags = NormalizeHashtags(hashtags),
            SearchKeywords = [.. searchKeywords],
            AiScore = Math.Clamp(aiScore, 0, 100),
            AiRationale = aiRationale,
            DurationSeconds = durationSeconds,
            Status = PostStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now,
        };
        post._assets.AddRange(assets.OrderBy(a => a.Order));
        post.EnsureAssetsFitFormat();
        return post;
    }

    /// <summary>Moves a draft into the library (idempotent).</summary>
    public void Save(DateTimeOffset now)
    {
        if (Status == PostStatus.Saved) return;
        Status = PostStatus.Saved;
        SavedAt = now;
        UpdatedAt = now;
    }

    public void EditCopy(string caption, IEnumerable<string> hashtags, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(caption) && Format != PostFormat.Story)
            throw new DomainException("A caption is required.");
        Caption = caption.Trim();
        Hashtags = NormalizeHashtags(hashtags);
        UpdatedAt = now;
    }

    /// <summary>Caption followed by hashtags, as posted to Meta. Stories carry no caption.</summary>
    /// <param name="contactLine">Optional line (e.g. the WhatsApp chat link) placed between the caption and the hashtags.</param>
    public string ComposeCaption(string? captionOverride = null, string? contactLine = null)
    {
        if (Format == PostFormat.Story) return string.Empty;
        var caption = string.IsNullOrWhiteSpace(captionOverride) ? Caption : captionOverride.Trim();
        if (!string.IsNullOrWhiteSpace(contactLine)) caption = $"{caption}\n\n{contactLine.Trim()}";
        return Hashtags.Count == 0 ? caption : $"{caption}\n\n{string.Join(' ', Hashtags.Select(t => $"#{t}"))}";
    }

    /// <summary>Files that need deleting from storage together with the post.</summary>
    public IEnumerable<Guid> OwnedMediaFileIds => _assets.Where(a => a.MediaFileId is not null).Select(a => a.MediaFileId!.Value);

    private void EnsureAssetsFitFormat()
    {
        var media = _assets.Where(a => a.Role != PostAssetRole.Thumbnail).ToList();
        var (role, min, max) = Format switch
        {
            PostFormat.Reel => (PostAssetRole.Video, 1, 1),
            PostFormat.ImagePost or PostFormat.Story => (PostAssetRole.Image, 1, 1),
            PostFormat.Carousel => (PostAssetRole.Image, 2, 10), // Instagram allows 2–10 children
            _ => throw new DomainException($"Unknown format {Format}."),
        };
        if (media.Count < min || media.Count > max || media.Any(a => a.Role != role))
            throw new DomainException($"A {Format} needs {(min == max ? $"{min}" : $"{min}-{max}")} {role.ToString().ToLowerInvariant()} file(s).");
        if (_assets.Any(a => a.MediaFileId is null && string.IsNullOrWhiteSpace(a.ExternalUrl)))
            throw new DomainException("Every asset needs a stored file or a URL.");
    }

    private static List<string> NormalizeHashtags(IEnumerable<string> hashtags) =>
        [.. hashtags
            .Select(h => h.Trim().TrimStart('#').Replace(" ", string.Empty))
            .Where(h => h.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(30)];
}
