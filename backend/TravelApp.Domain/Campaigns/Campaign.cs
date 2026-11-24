using TravelApp.Domain.Common;
using TravelApp.Domain.Posts;
using TravelApp.Domain.Tours;
using static TravelApp.Domain.Campaigns.CampaignStatus;

namespace TravelApp.Domain.Campaigns;

/// <summary>
/// The creative brief: a tour package plus its generation rounds. Each round produces draft
/// <see cref="Posts.Post"/>s; saving and publishing those is the posts' business, not the campaign's.
/// </summary>
public sealed class Campaign : Entity
{
    private Campaign() { }

    public Guid AgencyId { get; private set; }
    public Guid CreatedByUserId { get; private set; }

    public string Title { get; private set; } = null!;
    public string Destination { get; private set; } = null!;
    public int DurationDays { get; private set; }
    public decimal PriceFrom { get; private set; }
    /// <summary>ISO 4217 code, e.g. USD.</summary>
    public string Currency { get; private set; } = null!;
    public PriceBasis PriceBasis { get; private set; }
    public string Itinerary { get; private set; } = null!;
    public List<string> Highlights { get; private set; } = [];
    public string? TargetAudience { get; private set; }

    /// <summary>The catalog tour this brief was started from (null if it was deleted or never saved).</summary>
    public Guid? TourId { get; private set; }
    public SourcingMode SourcingMode { get; private set; }
    /// <summary>Media-library assets the user picked for this campaign; empty means "match from the whole library".</summary>
    public List<Guid> PinnedMediaAssetIds { get; private set; } = [];
    /// <summary>Post formats each round produces (one post per format × concept).</summary>
    public List<PostFormat> Formats { get; private set; } = [PostFormat.Reel];

    /// <summary>Reel soundtrack: matched to each idea's mood, one chosen track, or none.</summary>
    public MusicMode MusicMode { get; private set; }
    /// <summary>The agency track used when <see cref="MusicMode"/> is Track (null if it was deleted).</summary>
    public Guid? MusicTrackId { get; private set; }

    /// <summary>What the Reels are built from (video clips by default).</summary>
    public ReelStyle ReelStyle { get; private set; }
    /// <summary>Media-library folder the campaign draws from (null = the whole library).</summary>
    public Guid? SourceFolderId { get; private set; }

    /// <summary>Sample posts made for this campaign (one per format); formats without one use the agency's.</summary>
    public List<Guid> SampleIds { get; private set; } = [];

    /// <summary>Who writes this campaign's copy: the AI (default) or a connected tool that sent it.</summary>
    public CopySource CopySource { get; private set; }
    /// <summary>The connected tool that wrote the copy (e.g. "Claude"), shown on its posts.</summary>
    public string? CopyToolName { get; private set; }
    /// <summary>The posts a connected tool wrote (only when <see cref="CopySource"/> is Supplied); a retry renders them again.</summary>
    public List<SuppliedPost> SuppliedPosts { get; private set; } = [];

    /// <summary>AI clips reserved for the current round (0 when none), and the usage month they count against.</summary>
    public int AiClipsReserved { get; private set; }
    public DateOnly? AiClipsMonth { get; private set; }

    public CampaignStatus Status { get; private set; }
    /// <summary>
    /// Incremented every time generation is (re)dispatched. Callbacks carry the round they were
    /// started for, so a late result from a superseded round can't overwrite a newer one.
    /// </summary>
    public int GenerationRound { get; private set; }
    public int RevisionCount { get; private set; }
    public string? RevisionNotes { get; private set; }
    public string? LastError { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    public static Campaign Create(
        Guid agencyId,
        Guid createdByUserId,
        string title,
        string destination,
        int durationDays,
        decimal priceFrom,
        string currency,
        string itinerary,
        IEnumerable<string> highlights,
        string? targetAudience,
        DateTimeOffset now,
        Guid? tourId = null,
        SourcingMode sourcingMode = SourcingMode.StockOnly,
        IEnumerable<Guid>? pinnedMediaAssetIds = null,
        IEnumerable<PostFormat>? formats = null,
        PriceBasis priceBasis = PriceBasis.PerPerson,
        MusicMode musicMode = MusicMode.Auto,
        Guid? musicTrackId = null,
        IEnumerable<Guid>? sampleIds = null,
        ReelStyle reelStyle = ReelStyle.Videos,
        Guid? sourceFolderId = null) => new()
    {
        ReelStyle = Enum.IsDefined(reelStyle) ? reelStyle : throw new DomainException("Choose what the Reels are made from."),
        SourceFolderId = sourceFolderId,
        SampleIds = [.. (sampleIds ?? []).Distinct()],
        PriceBasis = Enum.IsDefined(priceBasis) ? priceBasis : throw new DomainException("Choose whether the price is per person or for the whole package."),
        MusicMode = !Enum.IsDefined(musicMode) ? throw new DomainException("Choose how the videos get their music.")
            : musicMode == MusicMode.Track && musicTrackId is null ? throw new DomainException("Choose a track, or let the music be picked automatically.")
            : musicMode,
        MusicTrackId = musicMode == MusicMode.Track ? musicTrackId : null,
        Formats = NormalizeFormats(formats),
        TourId = tourId,
        SourcingMode = sourcingMode,
        PinnedMediaAssetIds = [.. (pinnedMediaAssetIds ?? []).Distinct()],
        AgencyId = agencyId,
        CreatedByUserId = createdByUserId,
        Title = title.Trim(),
        Destination = destination.Trim(),
        DurationDays = durationDays,
        PriceFrom = priceFrom,
        Currency = currency.Trim().ToUpperInvariant(),
        Itinerary = itinerary.Trim(),
        Highlights = [.. highlights.Select(h => h.Trim()).Where(h => h.Length > 0)],
        TargetAudience = string.IsNullOrWhiteSpace(targetAudience) ? null : targetAudience.Trim(),
        Status = Draft,
        CreatedAt = now,
        UpdatedAt = now,
    };

    /// <summary>Distinct, in canonical order (Reel, ImagePost, Carousel, Story); empty means Reel.</summary>
    private static List<PostFormat> NormalizeFormats(IEnumerable<PostFormat>? formats)
    {
        var list = (formats ?? []).Distinct().Order().ToList();
        if (list.Any(f => !Enum.IsDefined(f))) throw new DomainException("Unknown post format.");
        return list.Count == 0 ? [PostFormat.Reel] : list;
    }

    /// <summary>
    /// A connected tool wrote the posts: rounds render exactly these (no AI copy, no stock footage).
    /// Only before the first round. The formats and picked media follow the posts.
    /// </summary>
    public void UseSuppliedCopy(string toolName, IEnumerable<SuppliedPost> posts, string defaultCallToAction)
    {
        EnsureStatus(Draft, "take ready-made posts");
        var name = toolName.Trim();
        if (name.Length == 0) name = "Connected tool";
        SuppliedPosts = SuppliedCopy.Normalize(posts, defaultCallToAction);
        CopySource = CopySource.Supplied;
        CopyToolName = name.Length > 60 ? name[..60] : name;
        Formats = NormalizeFormats(SuppliedPosts.Select(p => p.Format));
        SourcingMode = SourcingMode.UserOnly;
        PinnedMediaAssetIds = [.. SuppliedPosts.SelectMany(p => p.MediaAssetIds).Distinct()];
    }

    public bool IsCurrentRound(int round) => round == GenerationRound;

    /// <summary>True while a round is rendering and a content-ready callback is expected.</summary>
    public bool IsGenerating => Status is Generating or Revising;

    // The transition table says which moves are legal at all; these guards pin each action to the
    // one state it belongs to (e.g. Failed → Revising is a retry, never a new revision request).

    public void StartGeneration(DateTimeOffset now)
    {
        EnsureStatus(Draft, "start generation");
        TransitionTo(Generating, now);
        BeginRound();
    }

    public void RequestRevision(string notes, DateTimeOffset now)
    {
        EnsureStatus(AwaitingReview, "request a revision");
        TransitionTo(Revising, now);
        RevisionNotes = notes.Trim();
        RevisionCount++;
        // A revision is written by the AI: the tool's posts stay as they were, its media is reused.
        if (CopySource == CopySource.Supplied)
        {
            CopySource = CopySource.Generated;
            SourcingMode = SourcingMode.HybridBlend;
        }
        BeginRound();
    }

    public void RetryGeneration(DateTimeOffset now)
    {
        EnsureStatus(Failed, "retry generation");
        TransitionTo(RevisionCount > 0 ? Revising : Generating, now);
        BeginRound();
    }

    /// <summary>The round's posts were stored; the campaign is ready for review.</summary>
    public void CompleteRound(int round, DateTimeOffset now)
    {
        EnsureCurrentRound(round);
        TransitionTo(AwaitingReview, now);
    }

    public void MarkGenerationFailed(int round, string error, DateTimeOffset now)
    {
        EnsureCurrentRound(round);
        TransitionTo(Failed, now);
        LastError = error;
    }

    /// <summary>Records the clips reserved for the round that is about to be dispatched.</summary>
    public void ReserveAiClips(int clips, DateOnly month)
    {
        if (!IsGenerating) throw new DomainException("AI clips are reserved for a round that is starting.");
        if (SourcingMode != SourcingMode.AiGenerated) throw new DomainException("Only AI-generated footage uses AI clips.");
        if (AiClipsReserved > 0) throw new DomainException("This round already has AI clips reserved.");
        if (clips <= 0) throw new DomainException("Reserve at least one clip.");
        AiClipsReserved = clips;
        AiClipsMonth = month;
    }

    /// <summary>Hands the round's reservation to the caller for settling, exactly once.</summary>
    public (int Clips, DateOnly Month)? TakeAiReservation()
    {
        if (AiClipsReserved == 0 || AiClipsMonth is not { } month) return null;
        var reservation = (AiClipsReserved, month);
        AiClipsReserved = 0;
        AiClipsMonth = null;
        return reservation;
    }

    private void BeginRound()
    {
        GenerationRound++;
        LastError = null;
    }

    private void EnsureStatus(CampaignStatus required, string action)
    {
        if (Status != required)
            throw new DomainException($"This campaign can't {action} right now. Reload the page to see its latest state.");
    }

    private void EnsureCurrentRound(int round)
    {
        if (!IsCurrentRound(round))
            throw new DomainException("These drafts were replaced by a newer version of the campaign.");
    }

    private void TransitionTo(CampaignStatus target, DateTimeOffset now)
    {
        CampaignStateMachine.EnsureCanTransition(Status, target);
        Status = target;
        UpdatedAt = now;
    }
}
