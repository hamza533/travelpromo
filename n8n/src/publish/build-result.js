// Publish-result callback. IDs of channels that succeeded are reported even when another
// channel failed, so the backend records what is already live.
const { job, results, errors } = $input.first().json;

const payload = {
  publicationId: job.publicationId,
  succeeded: errors.length === 0,
  error: errors.length > 0 ? errors.join(' | ').slice(0, 2000) : null,
  facebookPostId: results.facebookPostId ?? null,
  instagramMediaId: results.instagramMediaId ?? null,
  metaAdId: results.metaAdId ?? null,
};

return [{ json: { payload } }];
