// ── Shared Graph API helpers (prepended to each Meta step by build-workflows.mjs) ──
const state = $input.first().json;
const { job, config } = state;
const helpers = this.helpers;

const GRAPH = `https://graph.facebook.com/${config.graphVersion}`;
const GRAPH_VIDEO = `https://graph-video.facebook.com/${config.graphVersion}`;

const sleep = (seconds) => new Promise((resolve) => setTimeout(resolve, seconds * 1000));

/** Calls the Graph API; throws an Error carrying Meta's own message on failure. */
async function graph(method, path, params, accessToken, base = GRAPH) {
  const qs = {};
  for (const [key, value] of Object.entries(params ?? {})) {
    if (value === undefined || value === null) continue;
    qs[key] = typeof value === 'object' ? JSON.stringify(value) : String(value);
  }

  const response = await helpers.httpRequest({
    method,
    url: `${base}/${path}`,
    qs,
    headers: { Authorization: `Bearer ${accessToken}` }, // keeps tokens out of URLs
    json: true,
    timeout: 120000,
    returnFullResponse: true,
    ignoreHttpStatusErrors: true,
  });

  let body = response.body;
  if (typeof body === 'string') {
    try { body = JSON.parse(body); } catch { /* leave as text */ }
  }
  if (response.statusCode >= 400 || body?.error) {
    const e = body?.error;
    throw new Error(e
      ? `${e.message} (code ${e.code}${e.error_subcode ? `/${e.error_subcode}` : ''})`
      : `HTTP ${response.statusCode} from ${path}`);
  }
  return body;
}

/** Polls `check()` until it returns true; `check` throws to abort. */
async function waitUntil(description, check) {
  for (let attempt = 1; attempt <= config.pollMaxAttempts; attempt++) {
    if (await check()) return;
    await sleep(config.pollIntervalSeconds);
  }
  throw new Error(`Timed out waiting for ${description}.`);
}

const next = (patch = {}) => [{ json: { ...state, ...patch } }];
const withResult = (key, value) => next({ results: { ...state.results, [key]: value } });
const withError = (channel, error) => next({ errors: [...state.errors, `${channel}: ${error.message ?? error}`] });
// ── End of shared helpers ──
