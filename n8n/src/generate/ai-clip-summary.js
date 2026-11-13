// AI footage summary for the content-ready callback: clips made (billed) and the stored ones,
// which the API turns into media-library assets. Empty when the round used no AI footage.
function aiClipSummary() {
  const seconds = $('Prepare job').first().json.job.sourcing?.ai?.clipSeconds ?? 5;
  let results = [];
  let stored = [];
  try {
    results = $('AI clip results').all().map((i) => i.json);
    stored = $('Store clip').all().map((i) => i.json);
  } catch {
    return { aiClipsGenerated: 0, aiSecondsGenerated: 0, aiClips: [] };
  }
  const made = results.filter((r) => r.made).length;
  const aiClips = results
    .map((r, k) => ({ r, s: stored[k] }))
    .filter(({ r, s }) => r.made && s?.relativePath)
    .map(({ r, s }) => ({
      relativePath: s.relativePath,
      posterRelativePath: s.posterRelativePath ?? null,
      width: s.width,
      height: s.height,
      durationSeconds: s.durationSeconds ?? null,
      concept: r.concept,
      prompt: r.prompt,
      keywords: r.keywords ?? [],
      url: s.url,
    }));
  return { aiClipsGenerated: made, aiSecondsGenerated: made * seconds, aiClips };
}
