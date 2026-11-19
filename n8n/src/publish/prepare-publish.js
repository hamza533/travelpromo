// Publication job from the backend + settings. Every Meta step below receives and returns this
// state object, appending to `results` / `errors` instead of throwing, so one failed channel
// (e.g. Instagram) doesn't hide what already succeeded (e.g. the Facebook post).
//
// Payload: { publicationId, postId, format, mediaUrls[], thumbnailUrl, caption, decryptedMetaToken,
//            pageId, instagramAccountId, adAccountId, publishToFacebook, publishToInstagram,
//            createAd, dailyBudget, instagramCaption, adGoal ("Reach" | "WhatsAppChats"),
//            adCountries[], adCaption, adGreeting, adPrefilledMessage }
const payload = $input.first().json.payload;

// ── Settings — edit here ──────────────────────────────────────────────────────
const config = {
  graphVersion: $env.TRAVELAPP_META_GRAPH_VERSION || 'v24.0',
  backendUrl: $env.TRAVELAPP_BACKEND_URL || 'http://backend:5000',
  // Paid ads: everything is created PAUSED, so no money is spent until someone reviews the
  // campaign in Ads Manager and activates it there.
  adStatus: 'PAUSED',
  adObjective: 'OUTCOME_AWARENESS',
  adCountries: ['US'], // fallback markets when the backend sends none (it sends the agency's country)
  // Instagram/ad video processing is asynchronous on Meta's side.
  pollIntervalSeconds: 10,
  pollMaxAttempts: 30,
};

// Reel: one MP4. ImagePost / Story: one JPEG. Carousel: 2–10 JPEGs in slide order.
const SUPPORTED_FORMATS = ['Reel', 'ImagePost', 'Carousel', 'Story'];

const errors = [];
const mediaUrls = payload.mediaUrls ?? [];
const job = {
  ...payload,
  videoUrl: payload.format === 'Reel' ? mediaUrls[0] : null,
  imageUrls: payload.format === 'Reel' ? [] : mediaUrls,
  // Stories have no caption field on either platform.
  caption: payload.format === 'Story' ? '' : payload.caption,
  // Instagram doesn't make links clickable: it gets the WhatsApp number as text (null = same as caption).
  instagramCaption: payload.format === 'Story' ? '' : (payload.instagramCaption ?? payload.caption),
};
const problem = !SUPPORTED_FORMATS.includes(payload.format)
  ? `Publishing ${payload.format} posts isn't supported.`
  : mediaUrls.length === 0
    ? 'The post has no media files.'
    : payload.format === 'Carousel' && (mediaUrls.length < 2 || mediaUrls.length > 10)
      ? 'A carousel needs 2 to 10 images.'
      : null;
if (problem) {
  errors.push(problem);
  job.publishToFacebook = false;
  job.publishToInstagram = false;
  job.createAd = false;
}
// Ads are built from one video or one photo (the API refuses carousel/story ads up front).
if (job.createAd && !['Reel', 'ImagePost'].includes(job.format)) {
  errors.push(`Ads: ${job.format} posts can't be turned into ads.`);
  job.createAd = false;
}

return [{ json: { job, config, results: {}, errors } }];
