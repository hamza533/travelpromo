// Collects the stock results of every stop (Pixabay videos and photos, index-aligned with the
// searches), then asks for embeddings of each stop and each result so footage can be ranked by how
// well it matches that stop — and off-topic results ("cones" → ice cream) dropped.
// Output: one item per embedding batch (≤ 100 texts); the candidate list rides on every item.
const { job, config } = $('Prepare job').first().json;
const scenes = $('Split concepts').first().json.scenes ?? [];
const queries = $('Stock queries').all().map((i) => i.json);
const videos = $('Pixabay videos').all().map((i) => i.json);
const photos = $('Pixabay photos').all().map((i) => i.json);

/** Pixabay video renditions: the portrait one if any, else the sharpest ≤ 1920 wide (cropped to 9:16 later). */
function pickRendition(hit) {
  const options = ['large', 'medium', 'small'].map((k) => hit.videos?.[k]).filter((v) => v?.url && v.width && v.height);
  return options.find((v) => v.height > v.width) ?? options.find((v) => v.width <= 1920) ?? options[0];
}

const candidates = [];
const seen = new Map(); // `${scene}:${id}` → candidate (the specific search wins over the broad one)
queries.forEach((q, k) => {
  const add = (c) => {
    const key = `${q.sceneIndex}:${c.id}`;
    const existing = seen.get(key);
    if (existing) { existing.specific ||= q.kind === 'specific'; return; }
    const candidate = { ...c, sceneIndex: q.sceneIndex, specific: q.kind === 'specific' };
    seen.set(key, candidate);
    candidates.push(candidate);
  };
  for (const hit of (videos[k]?.hits ?? []).slice(0, config.stockPerQuery)) {
    const r = pickRendition(hit);
    if (!r || (r.height <= r.width && r.width < 1280)) continue; // too small to crop to a sharp 9:16
    add({ id: `v${hit.id}`, type: 'video', url: r.url, width: r.width, height: r.height, durationSeconds: hit.duration, text: hit.tags ?? '', credit: `${hit.user ?? 'Unknown'} / Pixabay`, sourceUrl: hit.pageURL });
  }
  for (const hit of (photos[k]?.hits ?? []).slice(0, config.stockPerQuery)) {
    if (!hit.largeImageURL) continue;
    add({ id: `p${hit.id}`, type: 'image', url: hit.largeImageURL, width: hit.imageWidth, height: hit.imageHeight, text: hit.tags ?? '', credit: `${hit.user ?? 'Unknown'} / Pixabay`, sourceUrl: hit.pageURL });
  }
});

// What each stop should look like, and what each result shows (Pixabay tags).
const sceneText = (s) => [s.place, s.description, s.broadQuery, job.destination].filter(Boolean).join('. ');
const texts = [
  ...scenes.map((s) => ({ text: sceneText(s), taskType: 'RETRIEVAL_QUERY' })),
  ...candidates.map((c) => ({ text: c.text || c.credit, taskType: 'RETRIEVAL_DOCUMENT' })),
];
const requests = texts.map((t) => ({
  model: `models/${config.embeddingModel}`,
  content: { parts: [{ text: t.text.slice(0, 500) }] },
  taskType: t.taskType,
  outputDimensionality: config.embeddingDimensions,
}));

const batches = [];
for (let i = 0; i < requests.length; i += 100) batches.push(requests.slice(i, i + 100));
if (batches.length === 0) batches.push([{ model: `models/${config.embeddingModel}`, content: { parts: [{ text: job.destination }] }, taskType: 'RETRIEVAL_QUERY', outputDimensionality: config.embeddingDimensions }]);

const searchErrors = [...videos, ...photos].map((r) => r?.error).filter(Boolean).map((e) => (typeof e === 'string' ? e : e.message ?? 'search failed'));

return batches.map((batch, index) => ({
  json: { embedRequest: { requests: batch }, batchIndex: index, candidates, sceneCount: scenes.length, searchErrors: searchErrors.slice(0, 5) },
}));
