// Picks media per concept and builds the Remotion render request.
// The three inputs are index-aligned: each HTTP node emits exactly one item per concept
// (failed searches emit an `error` item in place because they use "continue on fail").
// Sourcing modes: StockOnly (Pexels/Pixabay), UserOnly (the agency's library), HybridBlend
// (best-matching library media first, stock fills the remaining scenes).
const { job, config } = $('Prepare job').first().json;
const concepts = $('Split concepts').all().map((i) => i.json);
const pexels = $('Pexels videos').all().map((i) => i.json);
const pixabay = $('Pixabay photos').all().map((i) => i.json);

const MAX_CLIPS = 3;
const MAX_PHOTOS = 3;
const MAX_SCENES = 6;

const sourcing = job.sourcing ?? { mode: 'StockOnly', assets: [] };
// For AiGenerated, these are the campaign's AI clips from earlier rounds (reused on reruns).
const library = sourcing.mode === 'StockOnly' ? [] : sourcing.assets ?? [];

// AI clips made and stored in this round (AiGenerated only), index-aligned with their prompts.
let freshClips = [];
if (sourcing.mode === 'AiGenerated') {
  try {
    const results = $('AI clip results').all().map((i) => i.json);
    const stored = $('Store clip').all().map((i) => i.json);
    freshClips = results
      .map((r, k) => ({ ...r, stored: stored[k] }))
      .filter((c) => c.made && c.stored?.url);
  } catch {
    // Branch didn't run (reusing earlier clips).
  }
}

// Scene query embeddings (one per concept), when the embed step ran and succeeded.
let queryVectors = [];
try {
  queryVectors = ($('Gemini: embed scenes').first().json.embeddings ?? []).map((e) => e.values);
} catch {
  // Not executed (stock only) — tag matching alone.
}

const words = (text) =>
  new Set(
    String(text ?? '')
      .toLowerCase()
      .split(/[^\p{L}\p{N}]+/u)
      .filter((w) => w.length > 2),
  );

function cosine(a, b) {
  if (!a || !b || a.length !== b.length) return null;
  let dot = 0, na = 0, nb = 0;
  for (let i = 0; i < a.length; i++) {
    dot += a[i] * b[i];
    na += a[i] * a[i];
    nb += b[i] * b[i];
  }
  return na && nb ? dot / Math.sqrt(na * nb) : null;
}

/** 0..1 relevance of a library asset to a concept: semantic similarity blended with tag overlap. */
function relevance(asset, concept, index) {
  const query = words([job.destination, ...(concept.searchKeywords ?? [])].join(' '));
  const doc = words([asset.title, ...(asset.tags ?? []), asset.description].join(' '));
  let hits = 0;
  for (const w of query) if (doc.has(w)) hits++;
  const overlap = query.size ? Math.min(1, hits / Math.min(4, query.size)) : 0;
  const sim = cosine(queryVectors[index], asset.embedding);
  // Gemini similarities for related travel footage sit around 0.55–0.8; stretch that to 0..1.
  return sim === null ? overlap : 0.65 * Math.max(0, Math.min(1, (sim - 0.45) / 0.35)) + 0.35 * overlap;
}

/** Library media for one concept, best first; rotated by concept so drafts don't all open on the same shot. */
function libraryMedia(concept, index) {
  return library
    .map((asset, order) => ({ asset, score: relevance(asset, concept, index), order }))
    .sort((a, b) => b.score - a.score || ((a.order + index) % library.length) - ((b.order + index) % library.length))
    .map(({ asset, score }) => ({
      score,
      media: {
        type: asset.type,
        url: asset.url,
        width: asset.width ?? undefined,
        height: asset.height ?? undefined,
        durationSeconds: asset.durationSeconds ?? undefined,
        credit: job.brandKit?.agencyName ?? '',
      },
    }));
}

const errorText = (response) => {
  const e = response?.error;
  if (!e) return null;
  return typeof e === 'string' ? e : (e.message ?? JSON.stringify(e));
};

function pexelsClips(response) {
  return (response?.videos ?? [])
    .map((video) => {
      const file = (video.video_files ?? [])
        .filter((f) => f.link && f.file_type === 'video/mp4' && f.height > f.width && f.width <= 1080)
        .sort((a, b) => b.width - a.width)[0];
      return file && {
        type: 'video',
        url: file.link,
        width: file.width,
        height: file.height,
        durationSeconds: video.duration,
        credit: `${video.user?.name ?? 'Unknown'} / Pexels`,
        sourceUrl: video.url,
      };
    })
    .filter(Boolean)
    .slice(0, MAX_CLIPS);
}

function pixabayPhotos(response) {
  return (response?.hits ?? [])
    .filter((h) => h.imageHeight > h.imageWidth)
    .map((h) => ({
      type: 'image',
      url: h.largeImageURL || h.webformatURL,
      width: h.imageWidth,
      height: h.imageHeight,
      credit: `${h.user ?? 'Unknown'} / Pixabay`,
      sourceUrl: h.pageURL,
    }))
    .slice(0, MAX_PHOTOS);
}

// Alternate clips and photos so the edit doesn't front-load one media type.
function interleave(a, b) {
  const out = [];
  for (let i = 0; i < Math.max(a.length, b.length); i++) {
    if (a[i]) out.push(a[i]);
    if (b[i]) out.push(b[i]);
  }
  return out;
}

// Reel soundtrack. "Track": the agency's chosen track. "Auto": the agency's track for the idea's
// mood (stable per campaign), else the renderer's built-in track for that mood, else any agency
// track. "None": silent.
const music = job.music ?? { mode: 'Auto', tracks: [] };
const stablePick = (list) => list[[...job.campaignId].reduce((h, ch) => (h * 31 + ch.charCodeAt(0)) >>> 0, 7) % list.length];
function musicFor(concept) {
  const tracks = music.tracks ?? [];
  if (music.mode === 'None') return { noMusic: true };
  if (music.mode === 'Track' && tracks.length) return { musicUrl: tracks[0].url };
  const matching = tracks.filter((t) => t.mood === concept.musicMood);
  if (matching.length) return { musicUrl: stablePick(matching).url };
  return tracks.length ? { fallbackMusicUrl: stablePick(tracks).url } : {};
}

// The agency's Reel sample sets the pace: fast = more, shorter scenes; slow = fewer, longer ones.
const reelSample = (job.samples ?? []).find((s) => s.format === 'Reel');
const reelPace = reelSample?.pace === 'fast' ? { scenes: MAX_SCENES, seconds: 15 }
  : reelSample?.pace === 'slow' ? { scenes: 4, seconds: 24 }
  : { scenes: MAX_SCENES, seconds: config.targetVideoSeconds };

const renderJobs = [];
const problems = [];

concepts.forEach((concept, i) => {
  const stock = () => interleave(pexelsClips(pexels[i]), pixabayPhotos(pixabay[i]));
  let media;
  if (sourcing.mode === 'UserOnly') {
    media = libraryMedia(concept, i).slice(0, MAX_SCENES).map((m) => m.media);
  } else if (sourcing.mode === 'AiGenerated') {
    // This round's AI clips open the video (earlier rounds' clips fill in), stock covers the rest
    // and replaces any clip that couldn't be made.
    const fresh = freshClips
      .filter((c) => c.concept === concept.concept)
      .map((c) => ({
        type: 'video',
        url: c.stored.url,
        width: c.stored.width,
        height: c.stored.height,
        durationSeconds: c.stored.durationSeconds ?? undefined,
        credit: 'AI-generated',
      }));
    const reused = libraryMedia(concept, i).map((m) => ({ ...m.media, credit: 'AI-generated' }));
    media = [...[...fresh, ...reused].slice(0, 2), ...stock()].slice(0, MAX_SCENES);
  } else if (sourcing.mode === 'HybridBlend' && library.length > 0) {
    // Relevant library shots (at least the top two), then stock for the rest; a library shot opens the video.
    const ranked = libraryMedia(concept, i);
    const own = ranked.filter((m, k) => k < 2 || m.score >= 0.35).slice(0, 4).map((m) => m.media);
    media = [...own, ...stock()].slice(0, MAX_SCENES);
  } else {
    media = stock();
  }

  if (media.length === 0) {
    const upstream = [errorText(pexels[i]), errorText(pixabay[i])].filter(Boolean).join('; ');
    const reason = sourcing.mode === 'UserOnly' ? ': no ready media in the library' : upstream ? `: ${upstream}` : ': no portrait results';
    problems.push(`${concept.concept} ("${concept.query}")${reason}`);
    return;
  }

  renderJobs.push({
    json: { concept, format: 'Reel', renderRequest: request('Reel', 'TourPromo', concept.concept, {
      hook: concept.hook,
      captions: concept.onScreenText,
      callToAction: concept.callToAction,
      musicMood: concept.musicMood,
      ...musicFor(concept),
      targetDurationSeconds: reelPace.seconds,
      media: media.slice(0, reelPace.scenes),
    }) },
  });
});

// The Reel jobs above are built for every concept; keep them only if Reels were requested, and
// add one still job per requested image format. Stills keep the relevance order (a clip shows a frame).
const formats = job.formats?.length ? job.formats : ['Reel'];
const stillMedia = (media) => media;

// A carousel needs at least two cards; build them from the reel copy if Gemini returned too few.
const carouselSlides = (c) =>
  c.slides?.length >= 2
    ? c.slides
    : [
        { kind: 'cover', title: c.imageHeadline || c.hook },
        ...(c.onScreenText ?? []).slice(0, 3).map((t) => ({ kind: 'highlight', title: t })),
        { kind: 'offer', title: job.itinerary.title, text: c.callToAction },
      ];

function request(format, composition, conceptName, props) {
  return {
    agencyId: job.agencyId,
    campaignId: job.campaignId,
    generationRound: job.generationRound,
    concept: conceptName,
    format,
    composition,
    props: {
      brandKit: job.brandKit,
      destination: job.destination,
      title: job.itinerary.title,
      durationDays: job.itinerary.durationDays,
      priceFrom: job.itinerary.priceFrom,
      currency: job.itinerary.currency,
      priceBasis: job.itinerary.priceBasis === 'Total' ? 'Total' : 'PerPerson',
      ...props,
    },
  };
}

const allJobs = [];
for (const reel of renderJobs) {
  const { concept } = reel.json;
  const media = reel.json.renderRequest.props.media;
  if (formats.includes('Reel')) allJobs.push(reel);

  const still = (format, composition, extra) => ({
    json: {
      concept,
      format,
      renderRequest: request(format, composition, concept.concept, { callToAction: concept.callToAction, media: stillMedia(media), ...extra }),
    },
  });
  if (formats.includes('ImagePost'))
    allJobs.push(still('ImagePost', 'TourImagePost', { headline: concept.imageHeadline || concept.hook, bullets: concept.bullets }));
  if (formats.includes('Carousel'))
    allJobs.push(still('Carousel', 'TourCarouselSlide', { headline: concept.imageHeadline || concept.hook, slides: carouselSlides(concept) }));
  if (formats.includes('Story'))
    allJobs.push(still('Story', 'TourStory', { headline: concept.storyHeadline || concept.imageHeadline || concept.hook, callToAction: concept.storyCallToAction || concept.callToAction }));
}
// Quick formats first: an image renders in seconds, a Reel takes much longer. Each post is shown
// in the studio as soon as it renders, so the user has something to review almost right away.
const RENDER_ORDER = ['ImagePost', 'Story', 'Carousel', 'Reel'];
allJobs.sort((a, b) => RENDER_ORDER.indexOf(a.json.format) - RENDER_ORDER.indexOf(b.json.format)); // stable: concept order kept
renderJobs.length = 0;
renderJobs.push(...allJobs);

if (renderJobs.length === 0) {
  throw new Error(`No ${sourcing.mode === 'UserOnly' ? 'library' : 'stock'} media for any concept. ${problems.join(' | ')}`);
}

return renderJobs;
