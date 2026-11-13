// Error branch: turns a failed step into a `succeeded: false` callback so the campaign moves
// to Failed (retryable) instead of staying in Generating forever.
const { job } = $('Prepare job').first().json;
const e = $input.first().json.error;

// HTTP node errors embed the API's whole (escaped) JSON response; keep just its message.
function concise(text) {
  const unescaped = String(text).replace(/\\"/g, '"').replace(/\\n/g, ' ');
  const apiMessage = /"message":\s*"([^"]+)"/.exec(unescaped)?.[1];
  const status = /^(\d{3})\b/.exec(String(text))?.[1];
  return apiMessage ? `${status ? `HTTP ${status}: ` : ''}${apiMessage}` : String(text);
}

const raw = typeof e === 'string' ? e : (e?.message ?? 'Unknown error');
const message = concise(raw);
const detail = typeof e === 'object' && e?.description && !raw.includes(e.description) ? ` - ${concise(e.description)}` : '';
const step = $prevNode?.name ?? 'Workflow';

const payload = {
  campaignId: job.campaignId,
  generationRound: job.generationRound,
  succeeded: false,
  error: `${step}: ${message}${detail}`.slice(0, 2000),
  posts: [],
  ...aiClipSummary(), // clips made before the failure are paid for: keep them
};

return [{ json: { payload } }];
