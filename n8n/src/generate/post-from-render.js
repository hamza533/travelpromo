// Shared by the per-post and final callbacks: one render job + the renderer's answer → a post
// (or null when that render failed, with the reason from renderFailure()).

/** What a usable render of each format must contain. */
const renderComplete = (format, files) =>
  format === 'Reel' ? files.some((f) => f.role === 'Video') : files.some((f) => f.role === 'Image');

function renderFailure(result) {
  const e = result?.error;
  if (!e) return 'renderer returned no files';
  return typeof e === 'string' ? e : (e.message ?? JSON.stringify(e));
}

function postFromRender({ concept: c, format = 'Reel' }, result) {
  if (!Array.isArray(result?.files) || !renderComplete(format, result.files)) return null;
  const headline =
    format === 'Story' ? c.storyHeadline || c.imageHeadline || c.hook
      : format === 'Reel' ? c.hook
        : c.imageHeadline || c.hook;
  return {
    format,
    concept: c.concept,
    headline: String(headline).slice(0, 300),
    caption: format === 'Story' ? '' : c.caption, // stories carry no caption on Instagram
    hashtags: c.hashtags,
    searchKeywords: c.searchKeywords,
    aiScore: c.aiScore,
    aiRationale: c.aiRationale,
    durationSeconds: result.durationSeconds ? Math.round(result.durationSeconds) : null,
    files: result.files.map((f) => ({
      relativePath: f.relativePath,
      contentType: f.contentType,
      role: f.role,
      order: f.order ?? 0,
      width: f.width ?? null,
      height: f.height ?? null,
    })),
  };
}
