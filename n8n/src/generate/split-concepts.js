// Parses Gemini's structured output into one item per concept and sanitizes every field
// to the limits the backend validates. Each item's `query` drives the stock media searches.
const { job } = $('Prepare job').first().json;
const response = $input.first().json;

const candidate = response.candidates?.[0];
const text = (candidate?.content?.parts ?? []).map((p) => p.text ?? '').join('');
if (!text) throw new Error(`Gemini returned no content (finishReason: ${candidate?.finishReason ?? 'unknown'}).`);

let parsed;
try {
  parsed = JSON.parse(text);
} catch {
  throw new Error('Gemini returned text that is not valid JSON.');
}

const CONCEPTS = ['Adventure', 'Luxury', 'Value'];
const clean = (value) => String(value ?? '').trim();
const cleanList = (values, max) => (Array.isArray(values) ? values : []).map(clean).filter(Boolean).slice(0, max);

const seen = new Set();
const concepts = [];
for (const c of parsed.concepts ?? []) {
  if (!CONCEPTS.includes(c.concept) || seen.has(c.concept)) continue;
  seen.add(c.concept);
  concepts.push(c);
}
if (concepts.length === 0) throw new Error('Gemini returned no usable concepts.');

// Agency default hashtags (Settings → Preferences) come first, then the AI's, de-duplicated.
const defaultHashtags = job.preferences?.defaultHashtags ?? [];
const defaultCallToAction = job.preferences?.defaultCallToAction || 'Book now';
const normalizeTag = (h) => h.replace(/^#+/, '').replace(/\s+/g, '');
const mergeHashtags = (aiTags) => {
  const seen = new Set();
  return [...defaultHashtags, ...aiTags].map(normalizeTag).filter((tag) => {
    const key = tag.toLowerCase();
    if (!tag || seen.has(key)) return false;
    seen.add(key);
    return true;
  }).slice(0, 30);
};

const clip = (value, max) => clean(value).slice(0, max);

// Carousel: cover first, offer last, highlights between; tolerate the model getting kinds wrong.
function cleanSlides(slides) {
  const list = (Array.isArray(slides) ? slides : [])
    .map((s) => ({ kind: s?.kind, title: clip(s?.title, 60), text: clip(s?.text, 140) }))
    .filter((s) => s.title)
    .slice(0, 5);
  return list.map((s, i) => ({ ...s, kind: i === 0 ? 'cover' : i === list.length - 1 && list.length > 1 ? 'offer' : 'highlight' }));
}

// Itinerary stops the footage follows, in travel order (shared by the three concepts). A model that
// leaves them out falls back to the first concept's keywords, each anchored to the destination.
const scenes = (Array.isArray(parsed.scenes) ? parsed.scenes : [])
  .map((s) => ({
    place: clip(s?.place, 80),
    query: clip(s?.query, 100),
    broadQuery: clip(s?.broadQuery, 100),
    description: clip(s?.description, 200),
  }))
  .filter((s) => s.query || s.broadQuery)
  .slice(0, 6);
if (scenes.length === 0) {
  for (const keyword of cleanList(concepts[0].searchKeywords, 5)) {
    scenes.push({ place: keyword, query: `${keyword} ${job.destination}`.slice(0, 100), broadQuery: keyword.slice(0, 100), description: keyword });
  }
}

return concepts.map((c) => {
  const searchKeywords = cleanList(c.searchKeywords, 5);
  return {
    json: {
      concept: c.concept,
      hook: clean(c.hook).slice(0, 300),
      caption: clean(c.caption).slice(0, 2200),
      hashtags: mergeHashtags(cleanList(c.hashtags, 30)),
      searchKeywords,
      onScreenText: cleanList(c.onScreenText, 5).map((line) => line.slice(0, 60)),
      callToAction: clean(c.callToAction).slice(0, 40) || defaultCallToAction,
      musicMood: clean(c.musicMood) || 'upbeat',
      aiScore: Math.min(100, Math.max(0, Number(c.aiScore) || 0)),
      aiRationale: clean(c.aiRationale).slice(0, 2000),
      query: (searchKeywords[0] || job.destination).slice(0, 100),
      scenes,
      // Still formats (absent when not requested).
      imageHeadline: clip(c.imageHeadline, 70) || null,
      bullets: cleanList(c.bullets, 3).map((b) => b.slice(0, 40)),
      slides: cleanSlides(c.slides),
      storyHeadline: clip(c.storyHeadline, 50) || null,
      storyCallToAction: clip(c.storyCallToAction, 25) || null,
    },
  };
});
