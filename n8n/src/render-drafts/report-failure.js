// Error branch: a failed step becomes a `succeeded: false` callback, so the campaign turns Failed
// (retryable) instead of staying in Generating.
const { job } = $('Prepare job').first().json;
const e = $input.first().json.error;
const message = typeof e === 'string' ? e : (e?.message ?? 'Unknown error');

return [{
  json: {
    payload: {
      campaignId: job.campaignId,
      generationRound: job.generationRound,
      succeeded: false,
      error: `${$prevNode?.name ?? 'Workflow'}: ${message}`.slice(0, 2000),
      posts: [],
    },
  },
}];
