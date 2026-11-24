namespace TravelApp.Application.Common.Interfaces;

// Payloads sent to the automation engine. Serialized camelCase; this is the contract the n8n workflow reads.

public sealed record GenerationWorkflowRequest(
    Guid CampaignId,
    // The renderer writes into renders/{agencyId:N}/… of the shared media volume.
    Guid AgencyId,
    int GenerationRound,
    string Destination,
    ItineraryPayload Itinerary,
    BrandKitPayload BrandKit,
    ContentPreferencesPayload Preferences,
    string? RevisionNotes,
    SourcingPayload Sourcing,
    // "Reel" | "ImagePost" | "Carousel" | "Story" — one post per format × concept.
    IReadOnlyList<string> Formats,
    // Copy is written by the agency's own AI model (via the API's AI gateway), not the built-in one.
    bool UseOwnModelForCopy = false,
    MusicPayload? Music = null,
    // The agency's example posts (style guidance), at most one per requested format.
    IReadOnlyList<SamplePayload>? Samples = null,
    // "Videos" | "BestMatch" | "Photos": what Reel scenes are built from, stop by stop.
    string ReelStyle = "Videos");

/// <summary>
/// Reel soundtracks. Mode "Auto": the workflow picks a track whose mood matches each idea (else the
/// renderer's built-in tracks); "Track": the one track listed; "None": silent.
/// </summary>
public sealed record MusicPayload(string Mode, IReadOnlyList<MusicTrackPayload> Tracks);

public sealed record MusicTrackPayload(Guid Id, string Title, string Mood, string Url);

/// <summary>What the AI noticed in an example post, to match its style (never its facts).</summary>
public sealed record SamplePayload(
    string Format,
    string StyleNotes,
    string? ExampleCaption,
    string? Pace,
    string? TextDensity,
    string? MusicMood);

/// <summary>Footage source and, unless stock-only, the library candidates the workflow ranks per scene.</summary>
public sealed record SourcingPayload(
    string Mode,
    IReadOnlyList<UserMediaPayload> Assets,
    AiFootagePayload? Ai = null,
    // The agency chose these items (a folder or specific picks): in Blend they win their stops.
    bool Chosen = false);

/// <summary>
/// AI-generated footage for this round. <see cref="ClipsPerConcept"/> new clips are made per concept
/// (0 when the campaign's earlier clips, sent in Assets, are reused); never more than reserved.
/// </summary>
public sealed record AiFootagePayload(int ClipsPerConcept, int ClipSeconds, string AspectRatio, string Resolution);

public sealed record UserMediaPayload(
    Guid Id,
    // "video" | "image" — the composition's media type names.
    string Type,
    string Url,
    int? Width,
    int? Height,
    double? DurationSeconds,
    string Title,
    IReadOnlyList<string> Tags,
    string? Description,
    float[]? Embedding,
    // Matching hints: the folder it sits in and a meaningful original file name (camera names left out).
    string? FolderName = null,
    string? FileName = null);

/// <summary>An upload to normalize (renderer) and analyse (Gemini vision + embedding).</summary>
public sealed record MediaProcessingWorkflowRequest(
    Guid AssetId,
    Guid AgencyId,
    // "Photo" | "Video"
    string Type,
    // Below the shared media root; the renderer reads it directly from the volume.
    string RelativePath,
    string ContentType,
    string Title,
    IReadOnlyList<string> Tags,
    // Tagging (vision) runs on the agency's own AI model.
    bool UseOwnModelForTagging = false);

/// <summary>Agency defaults the copywriting prompt must follow.</summary>
public sealed record ContentPreferencesPayload(
    string CaptionLanguage,
    string ToneOfVoice,
    bool UseEmojis,
    IReadOnlyList<string> DefaultHashtags,
    string DefaultCallToAction);

public sealed record ItineraryPayload(
    string Title,
    int DurationDays,
    decimal PriceFrom,
    string Currency,
    string Itinerary,
    IReadOnlyList<string> Highlights,
    string? TargetAudience,
    // "PerPerson" | "Total" — copy and the price badge must state it.
    string PriceBasis = "PerPerson");

public sealed record BrandKitPayload(
    string AgencyName,
    string? LogoUrl,
    string PrimaryColor,
    string SecondaryColor,
    string AccentColor,
    string FontFamily,
    // Contact details printed on the outro / image posts.
    string? Tagline,
    string? ContactPhone,
    string? WhatsAppNumber,
    string? Website);

/// <summary>One publication: a post's media to the chosen platforms of one Meta account.</summary>
public sealed record PublishWorkflowRequest(
    Guid PublicationId,
    Guid PostId,
    string Format,
    // Public URLs Meta downloads, in order (Reel: [video]; Carousel: slides; Image/Story: [image]).
    IReadOnlyList<string> MediaUrls,
    string? ThumbnailUrl,
    string Caption,
    string DecryptedMetaToken,
    string PageId,
    string? InstagramAccountId,
    string? AdAccountId,
    bool PublishToFacebook,
    bool PublishToInstagram,
    bool CreateAd,
    decimal? DailyBudget,
    // Instagram's text when it differs from Caption (WhatsApp number as plain text); null = same.
    string? InstagramCaption = null,
    // Paid ad: goal ("Reach" | "WhatsAppChats"), markets, and for chat ads the ad text without the
    // link line, the greeting and the message the customer's chat opens with.
    string AdGoal = "Reach",
    IReadOnlyList<string>? AdCountries = null,
    string? AdCaption = null,
    string? AdGreeting = null,
    string? AdPrefilledMessage = null);

/// <summary>Free-text notes → structured tour details (synchronous; the user is waiting).</summary>
public sealed record TourDraftWorkflowRequest(string Prompt, string Language, string DefaultCurrency, Guid? AgencyId = null, bool UseOwnModel = false);

/// <summary>Draft details the form is prefilled with; unknown fields are null.</summary>
public sealed record TourDraft(
    string? Title,
    string? Destination,
    int? DurationDays,
    decimal? PriceFrom,
    string? Currency,
    string? Itinerary,
    IReadOnlyList<string> Highlights,
    string? TargetAudience,
    // "PerPerson" | "Total"; null when the notes don't say.
    string? PriceBasis = null);

/// <summary>
/// An example post to read (renderer frames → AI vision): its style notes, pace, text amount and mood
/// guide new posts of that format. The files are under {agencyId:N}/sample/.
/// </summary>
public sealed record SampleAnalysisWorkflowRequest(
    Guid SampleId,
    Guid AgencyId,
    // "Reel" | "ImagePost" | "Carousel" | "Story"
    string Format,
    // "video" (Reel) or "image"
    string MediaType,
    IReadOnlyList<string> RelativePaths,
    string? ExampleCaption,
    // Read by the agency's own AI model (via the gateway) when it's set for media tagging.
    bool UseOwnModel = false);

/// <summary>
/// Posts a connected tool wrote: each job is rendered exactly as given (no AI copy, no stock footage),
/// then reported like generated posts (post-ready per post, content-ready at the end).
/// </summary>
public sealed record RenderDraftsWorkflowRequest(Guid CampaignId, Guid AgencyId, int GenerationRound, IReadOnlyList<RenderDraftJob> Jobs);

/// <summary>One render: the post's words (read back by the workflow's post-from-render step) and the renderer request.</summary>
public sealed record RenderDraftJob(RenderDraftCopy Concept, string Format, RenderDraftRequest RenderRequest);

/// <summary>Same field names as an AI concept, so the generation workflow's post step reads it unchanged.</summary>
public sealed record RenderDraftCopy(
    string Concept,
    string Hook,
    string ImageHeadline,
    string StoryHeadline,
    string Caption,
    IReadOnlyList<string> Hashtags,
    IReadOnlyList<string> SearchKeywords,
    decimal AiScore,
    string? AiRationale);

public sealed record RenderDraftRequest(Guid AgencyId, Guid CampaignId, int GenerationRound, string Concept, string Format, string Composition, RenderDraftProps Props);

/// <summary>The composition props (frontend/src/remotion/types.ts); format-specific fields are null when unused.</summary>
public sealed record RenderDraftProps(
    BrandKitPayload BrandKit,
    string Destination,
    string Title,
    int DurationDays,
    decimal PriceFrom,
    string Currency,
    string PriceBasis,
    string CallToAction,
    IReadOnlyList<RenderMediaPayload> Media,
    string? Headline = null,
    string? Hook = null,
    IReadOnlyList<string>? Captions = null,
    IReadOnlyList<string>? Bullets = null,
    IReadOnlyList<RenderSlidePayload>? Slides = null,
    string? MusicMood = null,
    string? MusicUrl = null,
    string? FallbackMusicUrl = null,
    bool? NoMusic = null,
    int? TargetDurationSeconds = null);

public sealed record RenderSlidePayload(string Kind, string Title, string? Text);

public sealed record RenderMediaPayload(string Type, string Url, int? Width, int? Height, double? DurationSeconds, string Credit);

public interface IWorkflowDispatcher
{
    /// <exception cref="Exceptions.UpstreamServiceException">n8n is unreachable, timed out or couldn't produce a draft.</exception>
    Task<TourDraft> DraftTourAsync(TourDraftWorkflowRequest request, CancellationToken cancellationToken);

    /// <exception cref="Exceptions.UpstreamServiceException">n8n is unreachable or rejected the request.</exception>
    Task DispatchGenerationAsync(GenerationWorkflowRequest request, CancellationToken cancellationToken);

    /// <exception cref="Exceptions.UpstreamServiceException">n8n is unreachable or rejected the request.</exception>
    Task DispatchRenderDraftsAsync(RenderDraftsWorkflowRequest request, CancellationToken cancellationToken);

    /// <exception cref="Exceptions.UpstreamServiceException">n8n is unreachable or rejected the request.</exception>
    Task DispatchPublishAsync(PublishWorkflowRequest request, CancellationToken cancellationToken);

    /// <exception cref="Exceptions.UpstreamServiceException">n8n is unreachable or rejected the request.</exception>
    Task DispatchMediaProcessingAsync(MediaProcessingWorkflowRequest request, CancellationToken cancellationToken);

    /// <exception cref="Exceptions.UpstreamServiceException">n8n is unreachable or rejected the request.</exception>
    Task DispatchSampleAnalysisAsync(SampleAnalysisWorkflowRequest request, CancellationToken cancellationToken);
}
