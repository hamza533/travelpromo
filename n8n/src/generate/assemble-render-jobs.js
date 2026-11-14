// Picks the footage for every post and builds the Remotion render requests.
//
// Footage follows the itinerary: the AI named the trip's stops in travel order ("scenes"), each stop
// was searched on Pixabay (videos + photos, exact place and a broad visual fallback), and every
// result and library item is scored by meaning against the stop (embeddings). Off-topic results are
// dropped. Each Reel then plays the stops in order, built from what the campaign asked for:
//   Videos (default) — the best clip per stop; a stop without a fitting clip uses its best photo.
//   BestMatch        — whichever clip or photo matches the stop best.
//   Photos           — photos only.
// Sourcing: StockOnly (Pixabay), UserOnly (the agency's library only), HybridBlend (a relevant
// library item wins its stop, stock fills the rest), AiGenerated (this round's AI clips open the
// Reel, the stops follow).
const { job, config } = $('Prepare job').first().json;
const concepts = $('Split concepts').all().map((i) => i.json);
const scenes = concepts[0]?.scenes ?? [];

const MAX_SCENES = 6;
const reelStyle = ['Videos', 'BestMatch', 'Photos'].includes(job.reelStyle) ? job.reelStyle : 'Videos';
const sourcing = job.sourcing ?? { mode: 'StockOnly', assets: [] };
// For AiGenerated, these are the campaign's AI clips from earlier rounds (reused on reruns).
const library = sourcing.mode === 'StockOnly' ? [] : sourcing.assets ?? [];

// ── Inputs from earlier steps ────────────────────────────────────────────────

// Stock candidates (one list on every batch item) and the embeddings, batch after batch: first the
// stops' vectors, then one per candidate.
let candidates = [];
let searchErrors = [];
let vectors = [];
try {
  const meta = $('Rank requests').first().json;
  candidates = meta.candidates ?? [];
  searchErrors = meta.searchErrors ?? [];
  for (const batch of $('Gemini: embed stock').all()) vectors.push(...(batch.json.embeddings ?? []).map((e) => e.values));
} catch {
  // Not executed: no stock step (shouldn't happen) — library only.
}
const haveVectors = vectors.length === scenes.length + candidates.length && vectors.length > 0;
const sceneVectors = haveVectors ? vectors.slice(0, scenes.length) : [];
candidates.forEach((c, k) => { c.vector = haveVectors ? vectors[scenes.length + k] : null; });

// AI clips made and stored in this round (AiGenerated only), index-aligned with their prompts.
let freshClips = [];
if (sourcing.mode === 'AiGenerated') {
  try {
    const results = $('AI clip results').all().map((i) => i.json);
    const stored = $('Store clip').all().map((i) => i.json);
    freshClips = results.map((r, k) => ({ ...r, stored: stored[k] })).filter((c) => c.made && c.stored?.url);
  } catch {
    // Branch didn't run (reusing earlier clips).
  }
}

// ── Scoring ──────────────────────────────────────────────────────────────────

const words = (text) => new Set(String(text ?? '').toLowerCase().split(/[^\p{L}\p{N}]+/u).filter((w) => w.length > 2));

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

/**
 * Word match, the fallback when embeddings failed. Strict on purpose (exact words, no stemming): the
 * whole place name must appear, or at least two of the broad search's words. "Passu Cones" must not
 * match "waffle cone".
 */
function wordMatch(scene, text) {
  const have = words(text);
  const place = [...words(scene.place)];
  if (place.length > 0 && place.every((w) => have.has(w))) return 0.7;
  const broad = [...words(scene.broadQuery)];
  const hits = broad.filter((w) => have.has(w)).length;
  return broad.length && hits >= Math.min(2, broad.length) ? 0.4 + 0.1 * hits : null;
}

/** 0..1 score of a stock result for its stop; null = off-topic (dropped). */
function stockScore(c, sceneIndex, relax) {
  const sim = cosine(sceneVectors[sceneIndex], c.vector);
  if (sim !== null) return sim < config.minStockSimilarity - relax ? null : sim + (c.specific ? 0.03 : 0);
  const w = wordMatch(scenes[sceneIndex], c.text);
  return w === null ? null : w + (c.specific ? 0.03 : 0);
}

/** 0..1 score of a library item for a stop: meaning + its name, folder, file name and tags. */
function libraryScore(asset, sceneIndex) {
  const scene = scenes[sceneIndex];
  const named = [asset.title, asset.folderName, asset.fileName, ...(asset.tags ?? [])].join(' ');
  const nameBonus = wordMatch(scene, named) === null ? 0 : 0.12; // its name/folder says it's this stop
  const sim = cosine(sceneVectors[sceneIndex], asset.embedding);
  if (sim !== null) return sim + nameBonus;
  return (wordMatch(scene, `${named} ${asset.description ?? ''}`) ?? 0) * 0.5 + nameBonus;
}

const toMedia = (m, credit) => ({
  type: m.type,
  url: m.url,
  width: m.width ?? undefined,
  height: m.height ?? undefined,
  durationSeconds: m.durationSeconds ?? undefined,
  credit: credit ?? m.credit ?? '',
  sourceUrl: m.sourceUrl ?? undefined, // where a stock item came from (attribution, audits)
});
const libraryMedia = (asset) => toMedia(asset, job.brandKit?.agencyName ?? '');

/**
 * Every post is vertical (4:5 or 9:16): a portrait shot keeps its subject, a wide landscape one gets
 * its sides cropped away. A small nudge, so a near-equal portrait shot wins.
 */
const framing = (m) => (!m.width || !m.height ? 0 : m.height > m.width ? 0.03 : m.width / m.height > 1.3 ? -0.02 : 0);

/** Per stop: the agency's library items (best first) and the stock results that really match it. */
function rankStops(relax) {
  return scenes.map((scene, s) => {
    const stock = sourcing.mode === 'UserOnly' ? [] : candidates
      .filter((c) => c.sceneIndex === s)
      .map((c) => {
        // `score` (with the framing nudge) orders shots of one type; `fit` (meaning only) is what
        // a clip is compared with a photo on, so landscape stock clips aren't pushed out of Reels.
        const fit = stockScore(c, s, relax);
        return { media: toMedia(c), fit, score: fit === null ? null : fit + framing(c), own: false };
      })
      .filter((x) => x.score !== null)
      .sort((a, b) => b.score - a.score);
    const bestStock = stock[0]?.score ?? -1;
    // AI footage: the library holds this campaign's earlier AI clips; they open the Reel instead.
    const own = sourcing.mode === 'AiGenerated' ? [] : library
      .map((asset) => ({ media: libraryMedia(asset), score: libraryScore(asset, s), own: true }))
      // My media: every item may fill a stop (ordered by fit). Blend: an item claims a stop when it's
      // relevant and fits about as well as the best stock result — or always when the agency chose
      // the items (a folder or picks): generic valley shots shouldn't beat a real photo of the place.
      .filter((x) => sourcing.mode === 'UserOnly'
        || (x.score >= config.minLibrarySimilarity - relax
            && (sourcing.chosen || x.score >= bestStock - config.ownScoreMargin)))
      .sort((a, b) => b.score - a.score);
    return { scene, own, stock };
  });
}

let stops = rankStops(0);
// Thin results (rare place, strict match): loosen the bar once rather than leave the post empty.
const covered = (list) => list.filter((st) => st.own.length + st.stock.length > 0).length;
if (covered(stops) < Math.min(2, scenes.length)) stops = rankStops(0.06);

// ── Choosing per post ────────────────────────────────────────────────────────

/** Candidates for one stop, in the order this campaign prefers them (own media first in Blend). */
function pool(stop) {
  return sourcing.mode === 'HybridBlend' ? [...stop.own, ...stop.stock] : [...stop.own, ...stop.stock].sort((a, b) => b.score - a.score);
}

/** A stop's unused candidates, split by type. `used` keeps a shot from showing twice in one post. */
function available(stop, used) {
  const all = pool(stop).filter((x) => !used.has(x.media.url));
  return { all, vids: all.filter((x) => x.media.type === 'video'), pics: all.filter((x) => x.media.type === 'image') };
}

/** The i-th best of a list (so the three drafts differ), marked used. */
function take(list, i, used) {
  const choice = list.length ? list[i % list.length] : null;
  if (choice) used.add(choice.media.url);
  return choice?.media ?? null;
}

/** One stop's media for idea i's Reel, by Reel footage style. */
function pickReel(stop, i, style, used) {
  const { all, vids, pics } = available(stop, used);
  if (style === 'Photos') return take(pics, i, used);
  if (style === 'BestMatch') return take(all, i, used);
  // Video clips: a clip must fit the stop nearly as well as its best photo — a real photo of the
  // place beats a generic clip of somewhere else.
  const fitOf = (x) => x.fit ?? x.score;
  const bestPhoto = Math.max(-1, ...pics.map(fitOf));
  const fittingVids = vids.filter((x) => x.own || fitOf(x) >= bestPhoto - config.videoScoreMargin);
  return take(fittingVids.length ? fittingVids : pics, i, used);
}

/** One stop's media for idea i's image posts: a photo, else a frame of a clip. */
function pickStill(stop, i, used) {
  const { vids, pics } = available(stop, used);
  return take(pics.length ? pics : vids, i, used);
}

const errorNote = searchErrors.length ? ` (stock search: ${searchErrors[0]})` : '';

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

const formats = job.formats?.length ? job.formats : ['Reel'];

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

const jobs = [];
const problems = [];

concepts.forEach((concept, i) => {
  // Reel: the stops in travel order. AI footage (paid) opens it: this round's clips for the idea,
  // then the campaign's earlier clips — a revision or retry reuses those instead of paying again.
  const reelUsed = new Set();
  const opening = sourcing.mode === 'AiGenerated'
    ? [
        ...freshClips
          .filter((c) => c.concept === concept.concept)
          .map((c) => toMedia({ type: 'video', url: c.stored.url, width: c.stored.width, height: c.stored.height, durationSeconds: c.stored.durationSeconds }, 'AI-generated')),
        ...(library.length ? [...library.slice(i % library.length), ...library.slice(0, i % library.length)] : [])
          .map((asset) => toMedia(asset, 'AI-generated')),
      ].slice(0, 2)
    : [];
  opening.forEach((m) => reelUsed.add(m.url));
  const reelMedia = [...opening, ...stops.map((stop) => pickReel(stop, i, reelStyle, reelUsed)).filter(Boolean)].slice(0, reelPace.scenes);

  // Stills: photos first (a clip shows one frame), starting at a different stop per idea.
  const stillUsed = new Set();
  const rotated = stops.length ? [...stops.slice(i % stops.length), ...stops.slice(0, i % stops.length)] : [];
  const stillList = rotated.map((stop) => pickStill(stop, i, stillUsed)).filter(Boolean);

  if (formats.includes('Reel')) {
    if (reelMedia.length === 0) {
      const ownPhotos = library.some((a) => a.type === 'image');
      problems.push(sourcing.mode === 'UserOnly' && reelStyle === 'Photos' && !ownPhotos
        ? `${concept.concept} Reel: your chosen media has no photos (choose Video clips or Best match, or add photos)`
        : `${concept.concept} Reel: no footage matched the itinerary${errorNote}`);
    }
    else jobs.push({
      json: { concept, format: 'Reel', renderRequest: request('Reel', 'TourPromo', concept.concept, {
        hook: concept.hook,
        captions: concept.onScreenText,
        callToAction: concept.callToAction,
        musicMood: concept.musicMood,
        ...musicFor(concept),
        targetDurationSeconds: reelPace.seconds,
        media: reelMedia,
      }) },
    });
  }

  if (stillList.length === 0) {
    if (formats.some((f) => f !== 'Reel')) problems.push(`${concept.concept} images: no footage matched the itinerary${errorNote}`);
    return;
  }
  const still = (format, composition, extra) => ({
    json: { concept, format, renderRequest: request(format, composition, concept.concept, { callToAction: concept.callToAction, media: stillList, ...extra }) },
  });
  if (formats.includes('ImagePost'))
    jobs.push(still('ImagePost', 'TourImagePost', { headline: concept.imageHeadline || concept.hook, bullets: concept.bullets }));
  if (formats.includes('Carousel'))
    jobs.push(still('Carousel', 'TourCarouselSlide', { headline: concept.imageHeadline || concept.hook, slides: carouselSlides(concept) }));
  if (formats.includes('Story'))
    jobs.push(still('Story', 'TourStory', { headline: concept.storyHeadline || concept.imageHeadline || concept.hook, callToAction: concept.storyCallToAction || concept.callToAction }));
});

// Quick formats first: an image renders in seconds, a Reel takes much longer. Each post is shown
// in the studio as soon as it renders, so the user has something to review almost right away.
const RENDER_ORDER = ['ImagePost', 'Story', 'Carousel', 'Reel'];
jobs.sort((a, b) => RENDER_ORDER.indexOf(a.json.format) - RENDER_ORDER.indexOf(b.json.format)); // stable: concept order kept

if (jobs.length === 0) {
  throw new Error(`No ${sourcing.mode === 'UserOnly' ? 'library' : 'stock'} footage matched the itinerary's stops. ${problems.join(' | ')}`);
}

return jobs;
