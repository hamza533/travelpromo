using TravelApp.Domain.Common;

namespace TravelApp.Domain.Media;

/// <summary>The moods the AI picks per idea; the same names as the built-in track folders.</summary>
public enum MusicMood
{
    Upbeat,
    Cinematic,
    Chill,
    Epic,
    Romantic,
}

/// <summary>
/// A soundtrack the agency uploaded for its Reels. Campaigns either pick one, or ("Automatic") get
/// the agency's track whose mood matches each idea, falling back to the built-in tracks.
/// </summary>
public sealed class MusicTrack : Entity
{
    public const int MaxTitleLength = 120;

    private MusicTrack() { }

    public Guid AgencyId { get; private set; }
    public string Title { get; private set; } = null!;
    public MusicMood Mood { get; private set; }
    public Guid FileId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    public static MusicTrack Create(Guid agencyId, string title, MusicMood mood, Guid fileId, DateTimeOffset now)
    {
        var track = new MusicTrack { AgencyId = agencyId, FileId = fileId, CreatedAt = now };
        track.Edit(title, mood, now);
        return track;
    }

    public void Edit(string title, MusicMood mood, DateTimeOffset now)
    {
        var clean = (title ?? string.Empty).Trim();
        if (clean.Length == 0) throw new DomainException("Give the track a name.");
        if (clean.Length > MaxTitleLength) throw new DomainException($"Keep the name under {MaxTitleLength} characters.");
        if (!Enum.IsDefined(mood)) throw new DomainException("Choose a mood for the track.");
        Title = clean;
        Mood = mood;
        UpdatedAt = now;
    }
}
