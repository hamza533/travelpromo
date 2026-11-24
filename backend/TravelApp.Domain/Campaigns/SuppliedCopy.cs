using TravelApp.Domain.Common;
using TravelApp.Domain.Posts;

namespace TravelApp.Domain.Campaigns;

/// <summary>Who writes a round's copy: the app's AI, or a connected tool (Claude, Cursor, Codex…) that sent it ready-made.</summary>
public enum CopySource
{
    Generated,
    Supplied,
}

/// <summary>One carousel card a connected tool wrote.</summary>
public sealed record SuppliedSlide(string Kind, string Title, string? Text);

/// <summary>
/// One post a connected tool wrote: its words and the library media to show, in order. The app only
/// lays it out with the brand kit and renders it; nothing is rewritten. <see cref="Concept"/> is the
/// post's slot (1st, 2nd, 3rd of its format), assigned by <see cref="SuppliedCopy.Normalize"/>.
/// </summary>
public sealed record SuppliedPost(
    PostFormat Format,
    VideoConcept Concept,
    string Headline,
    string Caption,
    IReadOnlyList<string> Hashtags,
    string CallToAction,
    IReadOnlyList<string> ReelLines,
    IReadOnlyList<string> Bullets,
    IReadOnlyList<SuppliedSlide> Slides,
    IReadOnlyList<Guid> MediaAssetIds,
    string? MusicMood);

public static class SuppliedCopy
{
    public const int MaxPosts = 12;
    /// <summary>One per concept slot (Adventure, Luxury, Value).</summary>
    public const int MaxPerFormat = 3;
    public const int MaxHeadlineLength = 120;
    public const int MaxCaptionLength = 2200;
    public const int MaxCallToActionLength = 40;
    public const int MaxReelLines = 8;
    public const int MaxLineLength = 60;
    public const int MaxBullets = 3;
    public const int MinSlides = 2;
    public const int MaxSlides = 10;
    public static readonly string[] SlideKinds = ["cover", "highlight", "offer"];
    public static readonly string[] MusicMoods = ["upbeat", "cinematic", "chill", "epic", "romantic"];

    /// <summary>How many library photos or clips a post of this format may show.</summary>
    public static (int Min, int Max) MediaRange(PostFormat format) => format switch
    {
        PostFormat.Reel => (1, 8),
        PostFormat.Carousel => (1, 10),
        _ => (1, 3),
    };

    /// <summary>
    /// Checks the posts and gives each its slot: the first post of a format is Adventure, the second
    /// Luxury, the third Value (the studio shows up to three per format). Trims text, drops empty
    /// lines and '#' signs.
    /// </summary>
    public static List<SuppliedPost> Normalize(IEnumerable<SuppliedPost> posts, string callToActionDefault)
    {
        var list = posts.ToList();
        if (list.Count == 0) throw new DomainException("Add at least one post.");
        if (list.Count > MaxPosts) throw new DomainException($"Send at most {MaxPosts} posts at a time.");

        var slots = new Dictionary<PostFormat, int>();
        var result = new List<SuppliedPost>(list.Count);
        foreach (var p in list)
        {
            if (!Enum.IsDefined(p.Format)) throw new DomainException("Unknown post format.");
            var slot = slots.GetValueOrDefault(p.Format);
            if (slot >= MaxPerFormat) throw new DomainException($"Send at most {MaxPerFormat} posts of each format at a time.");
            slots[p.Format] = slot + 1;
            var label = $"{Name(p.Format)} {slot + 1}";

            var headline = (p.Headline ?? "").Trim();
            if (headline.Length == 0) throw new DomainException($"{label}: a headline is required.");
            if (headline.Length > MaxHeadlineLength) throw new DomainException($"{label}: keep the headline under {MaxHeadlineLength} characters.");
            var caption = (p.Caption ?? "").Trim();
            if (p.Format != PostFormat.Story && caption.Length == 0) throw new DomainException($"{label}: a caption is required.");
            if (caption.Length > MaxCaptionLength) throw new DomainException($"{label}: keep the caption under {MaxCaptionLength} characters.");
            var cta = string.IsNullOrWhiteSpace(p.CallToAction) ? callToActionDefault.Trim() : p.CallToAction.Trim();
            if (cta.Length > MaxCallToActionLength) throw new DomainException($"{label}: keep the call to action under {MaxCallToActionLength} characters.");

            var lines = Clean(p.ReelLines);
            if (lines.Count > MaxReelLines || lines.Any(l => l.Length > MaxLineLength))
                throw new DomainException($"{label}: use at most {MaxReelLines} on-screen lines of up to {MaxLineLength} characters.");
            var bullets = Clean(p.Bullets);
            if (bullets.Count > MaxBullets || bullets.Any(b => b.Length > MaxLineLength))
                throw new DomainException($"{label}: use at most {MaxBullets} selling points of up to {MaxLineLength} characters.");

            var slides = (p.Slides ?? []).Select(s => new SuppliedSlide((s.Kind ?? "").Trim().ToLowerInvariant(), (s.Title ?? "").Trim(),
                string.IsNullOrWhiteSpace(s.Text) ? null : s.Text.Trim())).ToList();
            if (p.Format == PostFormat.Carousel)
            {
                if (slides.Count is < MinSlides or > MaxSlides) throw new DomainException($"{label}: a carousel needs {MinSlides} to {MaxSlides} cards.");
                if (slides.Any(s => !SlideKinds.Contains(s.Kind))) throw new DomainException($"{label}: each card is a cover, highlight or offer.");
                if (slides.Any(s => s.Title.Length is 0 or > 60 || s.Text?.Length > 160))
                    throw new DomainException($"{label}: each card needs a title (up to 60 characters) and at most 160 characters of text.");
            }
            else slides = [];

            var media = (p.MediaAssetIds ?? []).Distinct().ToList();
            var (min, max) = MediaRange(p.Format);
            if (media.Count < min || media.Count > max)
                throw new DomainException($"{label}: choose {min}{(max > min ? $" to {max}" : "")} photos or clips from the media library.");

            var mood = string.IsNullOrWhiteSpace(p.MusicMood) ? null : p.MusicMood.Trim().ToLowerInvariant();
            if (mood is not null && !MusicMoods.Contains(mood)) throw new DomainException($"{label}: the music mood is one of {string.Join(", ", MusicMoods)}.");

            result.Add(new SuppliedPost(p.Format, (VideoConcept)slot, headline, p.Format == PostFormat.Story ? "" : caption,
                [.. (p.Hashtags ?? []).Select(h => h.Trim().TrimStart('#')).Where(h => h.Length > 0).Distinct().Take(30)],
                cta, p.Format == PostFormat.Reel ? lines : [], p.Format == PostFormat.ImagePost ? bullets : [], slides, media,
                p.Format == PostFormat.Reel ? mood : null));
        }
        return result;
    }

    private static List<string> Clean(IEnumerable<string>? lines) =>
        [.. (lines ?? []).Select(l => l.Trim()).Where(l => l.Length > 0)];

    private static string Name(PostFormat format) => format switch
    {
        PostFormat.ImagePost => "Image post",
        _ => format.ToString(),
    };
}
