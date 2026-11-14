// One stock search per itinerary stop and kind: the exact place first, then a broad visual search
// for when the place itself has no stock footage. The Pixabay video and photo nodes run once per item.
const scenes = $('Split concepts').first().json.scenes ?? [];

const items = [];
scenes.forEach((scene, sceneIndex) => {
  const seen = new Set();
  for (const [kind, query] of [['specific', scene.query], ['broad', scene.broadQuery]]) {
    const q = String(query ?? '').trim().slice(0, 100);
    if (!q || seen.has(q.toLowerCase())) continue;
    seen.add(q.toLowerCase());
    items.push({ json: { sceneIndex, kind, query: q } });
  }
});

if (items.length === 0) items.push({ json: { sceneIndex: 0, kind: 'broad', query: String($('Prepare job').first().json.job.destination).slice(0, 100) } });
return items;
