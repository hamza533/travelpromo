// Job payload from the backend + pipeline settings + the Gemini request.
// Input: the verified payload (Respond to Webhook passes its input through).
const job = $input.first().json.payload;

// ── Settings — edit here ──────────────────────────────────────────────────────
const config = {
  geminiModel: 'gemini-flash-latest',
  // Tried when the primary model still fails after retries (e.g. 503 "high demand").
  geminiFallbackModel: 'gemini-flash-lite-latest',
  // Must match the model (and dimensionality) the media workflow embeds library assets with.
  embeddingModel: 'gemini-embedding-001',
  embeddingDimensions: 768,
  // AI footage (sourcing mode AiGenerated). Veo left the Gemini API on 2026-10-22; Omni Flash is its
  // successor there (~$0.07/s at 720p, no free tier). Clip count/length come from the backend.
  omniModel: 'gemini-omni-1.2-flash',
  rendererUrl: $env.TRAVELAPP_RENDERER_URL || 'http://renderer:3100',
  backendUrl: $env.TRAVELAPP_BACKEND_URL || 'http://backend:5000',
  targetVideoSeconds: 20,
  // Itinerary stops the footage follows (one Reel scene each), and stock results kept per search.
  minScenes: 4,
  maxScenes: 6,
  stockPerQuery: 4,
  // Stock results less similar than this to their stop are dropped (gemini-embedding-001 cosine).
  minStockSimilarity: 0.62,
  minLibrarySimilarity: 0.58,
  // "Video clips" Reels: a clip is used for a stop only if it scores within this of the stop's best photo.
  videoScoreMargin: 0.1,
  // Blend: the agency's own item wins a stop if it scores within this of the best stock result
  // (always, when the agency chose a folder or specific items).
  ownScoreMargin: 0.03,
};

const CONCEPTS = ['Adventure', 'Luxury', 'Value'];
// Formats to write copy for (older payloads don't send any → Reel only).
const formats = job.formats?.length ? job.formats : ['Reel'];
const wants = (f) => formats.includes(f);
const MUSIC_MOODS = ['upbeat', 'cinematic', 'chill', 'epic', 'romantic'];

const it = job.itinerary;
const brand = job.brandKit;
// Agency defaults from Settings → Preferences (older payloads may not carry them).
const prefs = job.preferences ?? { captionLanguage: 'English', toneOfVoice: 'Friendly', useEmojis: false, defaultCallToAction: 'Book now' };

const TONES = {
  Friendly: 'warm, upbeat and conversational',
  Luxury: 'refined, elegant and exclusive',
  Adventurous: 'energetic, bold and thrilling',
  Professional: 'clear, trustworthy and informative',
};

// The agency's example posts (one per format): match their style, never their facts.
const SAMPLE_LABEL = { Reel: 'Reels', ImagePost: 'image posts', Carousel: 'carousels', Story: 'stories' };
const TEXT_AMOUNT = { minimal: 'very little on-screen text', moderate: 'a moderate amount of on-screen text', heavy: 'plenty of on-screen text' };
const samples = (job.samples ?? []).filter((s) => formats.includes(s.format) && s.styleNotes);
const sampleGuide = samples.length
  ? `\n\nThe agency gave example posts they like. Match each format's style (hook style and length, tone, text amount,
emoji and hashtag use, call to action) while following all the rules above. Never copy facts, places, prices or
wording from the examples.\n${samples.map((s) => [
      `${SAMPLE_LABEL[s.format] ?? s.format}: ${s.styleNotes}`,
      s.textDensity ? `  Aim for ${TEXT_AMOUNT[s.textDensity] ?? s.textDensity}.` : null,
      s.format === 'Reel' && s.pace ? `  Pace: ${s.pace}${s.pace === 'fast' ? ' (short punchy onScreenText lines)' : s.pace === 'slow' ? ' (fewer, calmer onScreenText lines)' : ''}.` : null,
      s.format === 'Reel' && s.musicMood ? `  Prefer the music mood "${s.musicMood}" unless an angle clearly needs another.` : null,
      s.exampleCaption ? `  Their example caption (for voice, length and emoji use only):\n  """${String(s.exampleCaption).slice(0, 800)}"""` : null,
    ].filter(Boolean).join('\n')).join('\n')}`
  : '';

const systemPrompt = `You are a senior short-form video copywriter for tour and travel agencies.
You write concepts for Instagram and Facebook promos: ${formats.map((f) => ({ Reel: `9:16 Reels (${config.targetVideoSeconds}-30 seconds)`, ImagePost: '4:5 feed image posts', Carousel: '4:5 swipeable carousels', Story: '9:16 story images' })[f]).join(', ')}.
Write hook, caption, onScreenText and callToAction in ${prefs.captionLanguage}, in a ${TONES[prefs.toneOfVoice] ?? TONES.Friendly} tone.
Return exactly three concepts, one per angle:
- Adventure: thrill, discovery, activities.
- Luxury: comfort, exclusivity, premium experiences.
- Value: what is included, savings, price-to-experience ratio.
Rules:
- hook: the first line on screen, max 80 characters, scroll-stopping, no emojis.
- caption: 2-4 sentences for the post, max 600 characters, ends with a call to action, no hashtags.${prefs.useEmojis ? ' Use 1-3 fitting emojis.' : ' No emojis.'}
- hashtags: 5-10 relevant hashtags without the # sign, no spaces.
- searchKeywords: exactly 5 stock-footage search phrases IN ENGLISH (whatever the caption language) of 1-3 words, concrete visual subjects
  (e.g. "rice terrace aerial", "infinity pool sunset"), shootable in portrait, no brand names. Put the most
  representative phrase first.
- onScreenText: 3-5 short animated caption lines, max 40 characters each, in viewing order.
- callToAction: max 25 characters; the agency's usual one is "${prefs.defaultCallToAction}" — use it or a close variant.
- musicMood: one of ${MUSIC_MOODS.join(', ')}.
- aiScore: 0-100, your predicted engagement for this agency's audience relative to the other two concepts.
- aiRationale: one sentence explaining the score.${wants('ImagePost') || wants('Carousel') ? `
- imageHeadline: headline for a 4:5 feed image, max 55 characters, no emojis.` : ''}${wants('ImagePost') ? `
- bullets: exactly 3 selling points for the image post, max 32 characters each, no emojis.` : ''}${wants('Carousel') ? `
- slides: 4 or 5 swipeable carousel cards in order. The first has kind "cover" (a teaser title), the last
  has kind "offer" (the package name as title and what is included as text), the ones between have kind
  "highlight" (one highlight each). title max 45 characters, text max 110 characters, no emojis.` : ''}${wants('Story') ? `
- storyHeadline: 2-6 punchy words for a 9:16 story image, max 40 characters, no emojis.
- storyCallToAction: max 20 characters, an action that fits stories (e.g. "DM us to book").` : ''}
Only use facts present in the package details. Never invent prices, dates or inclusions.
When you mention the price, state it with its basis exactly as given (per person, or for the whole package).

Also return "scenes": the ${config.minScenes}-${config.maxScenes} visual stops of THIS itinerary in travel order, which the videos and images
will show one after another (shared by all three concepts). For each scene:
- place: the stop as named in the itinerary (e.g. "Attabad Lake"); only places and activities that are in the package.
- query: an English stock-photo search for exactly that place, including the region or country (e.g. "Attabad Lake Hunza").
- broadQuery: an English search of 2-4 concrete visual words that shows the same kind of scene anywhere, for when the
  exact place has no stock footage (e.g. "turquoise mountain lake boat"). Avoid words with another common meaning:
  write "jagged mountain peaks", never "cones"; "historic stone fort", never "fort" alone.
- description: one sentence (max 140 characters) describing the ideal shot, used to check that footage really matches.
${sampleGuide}`;

const lines = [
  `Agency: ${brand.agencyName}`,
  `Package: ${it.title}`,
  `Destination: ${job.destination}`,
  `Duration: ${it.durationDays} days`,
  it.priceBasis === 'Total'
    ? `Price: ${it.priceFrom} ${it.currency} for the whole package (total, not per person)`
    : `Price: from ${it.priceFrom} ${it.currency} per person`,
  it.targetAudience ? `Target audience: ${it.targetAudience}` : null,
  it.highlights?.length ? `Highlights:\n- ${it.highlights.join('\n- ')}` : null,
  `Itinerary:\n${String(it.itinerary).slice(0, 6000)}`,
  job.revisionNotes
    ? `\nThe client reviewed the previous drafts and asked for these changes. Apply them to all three concepts:\n${job.revisionNotes}`
    : null,
].filter(Boolean);

const conceptSchema = {
  type: 'OBJECT',
  properties: {
    concept: { type: 'STRING', format: 'enum', enum: CONCEPTS },
    hook: { type: 'STRING' },
    caption: { type: 'STRING' },
    hashtags: { type: 'ARRAY', items: { type: 'STRING' } },
    searchKeywords: { type: 'ARRAY', items: { type: 'STRING' }, minItems: 5, maxItems: 5 },
    onScreenText: { type: 'ARRAY', items: { type: 'STRING' } },
    callToAction: { type: 'STRING' },
    musicMood: { type: 'STRING', format: 'enum', enum: MUSIC_MOODS },
    aiScore: { type: 'NUMBER' },
    aiRationale: { type: 'STRING' },
  },
  required: ['concept', 'hook', 'caption', 'hashtags', 'searchKeywords', 'onScreenText', 'callToAction', 'musicMood', 'aiScore', 'aiRationale'],
  propertyOrdering: ['concept', 'hook', 'caption', 'hashtags', 'searchKeywords', 'onScreenText', 'callToAction', 'musicMood', 'aiScore', 'aiRationale'],
};

// Per-format copy, only for the formats this round renders (keeps the response small).
const extra = {};
if (wants('ImagePost') || wants('Carousel')) extra.imageHeadline = { type: 'STRING' };
if (wants('ImagePost')) extra.bullets = { type: 'ARRAY', items: { type: 'STRING' }, minItems: 3, maxItems: 3 };
if (wants('Carousel')) {
  extra.slides = {
    type: 'ARRAY',
    minItems: 4,
    maxItems: 5,
    items: {
      type: 'OBJECT',
      properties: {
        kind: { type: 'STRING', format: 'enum', enum: ['cover', 'highlight', 'offer'] },
        title: { type: 'STRING' },
        text: { type: 'STRING' },
      },
      required: ['kind', 'title', 'text'],
      propertyOrdering: ['kind', 'title', 'text'],
    },
  };
}
if (wants('Story')) {
  extra.storyHeadline = { type: 'STRING' };
  extra.storyCallToAction = { type: 'STRING' };
}
Object.assign(conceptSchema.properties, extra);
conceptSchema.required.push(...Object.keys(extra));
conceptSchema.propertyOrdering.push(...Object.keys(extra));

const sceneSchema = {
  type: 'OBJECT',
  properties: { place: { type: 'STRING' }, query: { type: 'STRING' }, broadQuery: { type: 'STRING' }, description: { type: 'STRING' } },
  required: ['place', 'query', 'broadQuery', 'description'],
  propertyOrdering: ['place', 'query', 'broadQuery', 'description'],
};

const geminiRequest = {
  systemInstruction: { parts: [{ text: systemPrompt }] },
  contents: [{ role: 'user', parts: [{ text: lines.join('\n') }] }],
  generationConfig: {
    temperature: 0.9,
    responseMimeType: 'application/json',
    responseSchema: {
      type: 'OBJECT',
      properties: {
        concepts: { type: 'ARRAY', items: conceptSchema, minItems: 3, maxItems: 3 },
        scenes: { type: 'ARRAY', items: sceneSchema, minItems: config.minScenes, maxItems: config.maxScenes },
      },
      required: ['concepts', 'scenes'],
      propertyOrdering: ['concepts', 'scenes'],
    },
  },
};

return [{ json: { job, config, geminiRequest } }];
