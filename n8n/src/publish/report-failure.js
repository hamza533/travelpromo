// Error branch for unexpected failures (a bug, not a Meta error — those are collected per channel).
const { job } = $('Prepare publish').first().json;
const e = $input.first().json.error;

const message = typeof e === 'string' ? e : (e?.message ?? 'Unknown error');
const step = $prevNode?.name ?? 'Workflow';

const payload = {
  publicationId: job.publicationId,
  succeeded: false,
  error: `${step}: ${message}`.slice(0, 2000),
  facebookPostId: null,
  instagramMediaId: null,
  metaAdId: null,
};

return [{ json: { payload } }];
