using TravelApp.Domain.Common;
using TravelApp.Domain.Posts;

namespace TravelApp.Domain.Samples;

/// <summary>Agency samples apply to every campaign; a campaign sample replaces it for one campaign.</summary>
public enum SampleScope
{
    Agency,
    Campaign,
}

public enum SampleStatus
{
    Analyzing,
    Ready,
    Failed,
}

public enum SamplePace
{
    Fast,
    Medium,
    Slow,
}

public enum SampleTextDensity
{
    Minimal,
    Moderate,
    Heavy,
}

/// <summary>
/// An example post the agency likes, for one format. The AI reads it once (style notes, pace, text
/// amount, music mood) and new posts of that format follow its style, never its facts.
/// </summary>
public sealed class SamplePost : Entity
{
    public const int MaxCaptionLength = 2200;
    public const int MaxStyleNotesLength = 1500;
    public const int MaxCarouselImages = 5;

    private SamplePost() { }

    public Guid AgencyId { get; private set; }
    public SampleScope Scope { get; private set; }
    /// <summary>The campaign it belongs to (Campaign scope); null until that campaign is created.</summary>
    public Guid? CampaignId { get; private set; }
    public PostFormat Format { get; private set; }
    /// <summary>MediaFiles (kind Sample): one video for a Reel, 2–5 images for a Carousel, else one image.</summary>
    public List<Guid> FileIds { get; private set; } = [];
    public string? ExampleCaption { get; private set; }

    public SampleStatus Status { get; private set; }
    public string? StyleNotes { get; private set; }
    public SamplePace? Pace { get; private set; }
    public SampleTextDensity? TextDensity { get; private set; }
    /// <summary>"upbeat" | "cinematic" | "chill" | "epic" | "romantic" (Reels).</summary>
    public string? MusicMood { get; private set; }
    public string? Error { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    public static SamplePost Create(Guid agencyId, SampleScope scope, PostFormat format, IReadOnlyList<Guid> fileIds, string? exampleCaption, DateTimeOffset now)
    {
        if (!Enum.IsDefined(scope)) throw new DomainException("Unknown sample scope.");
        if (!Enum.IsDefined(format)) throw new DomainException("Unknown post format.");
        var (min, max) = ExpectedFiles(format);
        if (fileIds.Count < min || fileIds.Count > max)
            throw new DomainException(format == PostFormat.Carousel
                ? $"A carousel sample needs {min} to {max} images."
                : format == PostFormat.Reel ? "A Reel sample is one video." : "This sample is one image.");

        var sample = new SamplePost
        {
            AgencyId = agencyId,
            Scope = scope,
            Format = format,
            FileIds = [.. fileIds],
            Status = SampleStatus.Analyzing,
            CreatedAt = now,
        };
        sample.SetCaption(exampleCaption, now);
        return sample;
    }

    public static (int Min, int Max) ExpectedFiles(PostFormat format) =>
        format == PostFormat.Carousel ? (2, MaxCarouselImages) : (1, 1);

    public void SetCaption(string? caption, DateTimeOffset now)
    {
        var clean = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
        if (clean is { Length: > MaxCaptionLength }) throw new DomainException($"Keep the example caption under {MaxCaptionLength} characters.");
        ExampleCaption = clean;
        UpdatedAt = now;
    }

    /// <summary>Links a campaign sample to the campaign created with it.</summary>
    public void AttachTo(Guid campaignId, DateTimeOffset now)
    {
        if (Scope != SampleScope.Campaign) throw new DomainException("Only a campaign sample can be attached to a campaign.");
        if (CampaignId is not null && CampaignId != campaignId) throw new DomainException("This sample already belongs to another campaign.");
        CampaignId = campaignId;
        UpdatedAt = now;
    }

    public void CompleteAnalysis(string styleNotes, SamplePace? pace, SampleTextDensity? textDensity, string? musicMood, DateTimeOffset now)
    {
        var notes = (styleNotes ?? string.Empty).Trim();
        if (notes.Length == 0) throw new DomainException("The analysis returned no style notes.");
        StyleNotes = notes.Length > MaxStyleNotesLength ? notes[..MaxStyleNotesLength] : notes;
        Pace = pace;
        TextDensity = textDensity;
        MusicMood = string.IsNullOrWhiteSpace(musicMood) ? null : musicMood.Trim().ToLowerInvariant();
        Status = SampleStatus.Ready;
        Error = null;
        UpdatedAt = now;
    }

    public void FailAnalysis(string error, DateTimeOffset now)
    {
        Status = SampleStatus.Failed;
        Error = error.Length > 1000 ? error[..1000] : error;
        UpdatedAt = now;
    }

    public void RetryAnalysis(DateTimeOffset now)
    {
        Status = SampleStatus.Analyzing;
        Error = null;
        UpdatedAt = now;
    }
}
