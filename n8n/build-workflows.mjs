// Builds the importable n8n workflow JSON from the Code-node sources in ./src.
//
//   docker run --rm -v "${PWD}/n8n:/n8n" -w /n8n node:22-alpine node build-workflows.mjs
//
// The generated files in ./workflows are committed; edit ./src and rebuild rather than editing
// the JSON (or the Code nodes in the n8n UI, which the next import would overwrite).
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';

// Line endings normalized: a Windows checkout (CRLF) must build the same JSON.
const src = (path) => readFileSync(new URL(`./src/${path}`, import.meta.url), 'utf8').replace(/\r\n/g, '\n').trimEnd();

// Stable ids so re-imports update nodes in place and webhook URLs never change.
const uuid = (seed) => {
  const h = createHash('sha1').update(seed).digest('hex');
  return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20, 32)}`;
};

export const CREDENTIALS = {
  gemini: { httpHeaderAuth: { id: 'tvlCredGemini001', name: 'Gemini API key' } },
  pixabay: { httpQueryAuth: { id: 'tvlCredPixabay01', name: 'Pixabay API key' } },
};

// ── Node factories ────────────────────────────────────────────────────────────

const node = (workflow, name, type, typeVersion, position, parameters, extra = {}) => ({
  id: uuid(`${workflow}:${name}`), name, type, typeVersion, position, parameters, ...extra,
});

const webhook = (wf, name, path, position) => node(wf, name, 'n8n-nodes-base.webhook', 2.1, position, {
  httpMethod: 'POST',
  path,
  responseMode: 'responseNode',
  options: { rawBody: true }, // signature is verified over the exact bytes received
}, { webhookId: uuid(`webhook:${path}`) });

const code = (wf, name, files, position, extra = {}) =>
  node(wf, name, 'n8n-nodes-base.code', 2, position, { jsCode: files.map(src).join('\n\n') }, extra);

const ifSignatureValid = (wf, name, position) => node(wf, name, 'n8n-nodes-base.if', 2.2, position, {
  conditions: {
    options: { caseSensitive: true, leftValue: '', typeValidation: 'strict', version: 2 },
    conditions: [{
      id: uuid(`${wf}:${name}:condition`),
      leftValue: '={{ $json.valid }}',
      rightValue: '',
      operator: { type: 'boolean', operation: 'true', singleValue: true },
    }],
    combinator: 'and',
  },
  options: {},
});

const ifTrue = (wf, name, expression, position) => node(wf, name, 'n8n-nodes-base.if', 2.2, position, {
  conditions: {
    options: { caseSensitive: true, leftValue: '', typeValidation: 'loose', version: 2 },
    conditions: [{
      id: uuid(`${wf}:${name}:condition`),
      leftValue: expression,
      rightValue: '',
      operator: { type: 'boolean', operation: 'true', singleValue: true },
    }],
    combinator: 'and',
  },
  options: {},
});

const respond = (wf, name, status, body, position) => node(wf, name, 'n8n-nodes-base.respondToWebhook', 1.1, position, {
  respondWith: 'json',
  responseBody: JSON.stringify(body),
  options: { responseCode: status },
});

const http = (wf, name, parameters, position, extra = {}) =>
  node(wf, name, 'n8n-nodes-base.httpRequest', 4.2, position, parameters, extra);

const signedCallback = (wf, name, path, configNode, position) => http(wf, name, {
  method: 'POST',
  url: `={{ $('${configNode}').first().json.config.backendUrl }}${path}`,
  sendHeaders: true,
  headerParameters: {
    parameters: [
      { name: 'X-TravelApp-Timestamp', value: '={{ $json.timestamp }}' },
      { name: 'X-TravelApp-Signature', value: '={{ $json.signature }}' },
    ],
  },
  sendBody: true,
  contentType: 'raw',
  rawContentType: 'application/json',
  body: '={{ $json.rawBody }}', // sent verbatim — must match the signed bytes
  options: { timeout: 30000 },
}, position, { retryOnFail: true, maxTries: 3, waitBetweenTries: 5000 }); // backend handlers are idempotent

/**
 * The agency's own AI model: the signed request goes to the API's AI gateway, which answers in
 * the built-in model's response shape (so the next node is the same either way). No retries: a
 * provider call is billed to the agency, and the gateway already reports a clear error.
 */
const ownModelCall = (wf, name, position, timeoutMs, onError) => http(wf, name, {
  method: 'POST',
  url: "={{ $env.TRAVELAPP_BACKEND_URL || 'http://backend:5000' }}/api/webhooks/n8n/ai/generate",
  sendHeaders: true,
  headerParameters: {
    parameters: [
      { name: 'X-TravelApp-Timestamp', value: '={{ $json.timestamp }}' },
      { name: 'X-TravelApp-Signature', value: '={{ $json.signature }}' },
    ],
  },
  sendBody: true,
  contentType: 'raw',
  rawContentType: 'application/json',
  body: '={{ $json.rawBody }}',
  options: { timeout: timeoutMs },
}, position, { onError });

const sticky = (wf, name, content, position, width, height) =>
  node(wf, name, 'n8n-nodes-base.stickyNote', 1, position, { content, width, height });

// ── Connections ───────────────────────────────────────────────────────────────

function wire(edges) {
  const connections = {};
  for (const [from, to, output = 0] of edges) {
    const outputs = (connections[from] ??= { main: [] }).main;
    while (outputs.length <= output) outputs.push([]);
    outputs[output].push({ node: to, type: 'main', index: 0 });
  }
  return connections;
}

const workflow = (id, name, nodes, edges, settings) => ({
  id,
  name,
  active: false,
  nodes,
  connections: wire(edges),
  settings: { executionOrder: 'v1', saveManualExecutions: true, ...settings },
  pinData: {},
  tags: [],
});

// ── Path A: generation & revision ─────────────────────────────────────────────

const G = 'generate';

/** Gemini REST call; `body` is an expression yielding the JSON body. Optional steps continue on failure. */
const geminiCall = (wf, name, urlExpression, body, position, extra = {}, timeoutMs = 60000) => http(wf, name, {
  method: 'POST',
  url: urlExpression,
  authentication: 'genericCredentialType',
  genericAuthType: 'httpHeaderAuth',
  sendBody: true,
  specifyBody: 'json',
  jsonBody: body,
  options: { timeout: timeoutMs },
}, position, { credentials: CREDENTIALS.gemini, retryOnFail: true, maxTries: 3, waitBetweenTries: 5000, ...extra });

/**
 * The main model gets one short try, then the round moves straight to the lighter fallback model,
 * which gets the retries. Busy (503), rate-limited (429) or slow answers from the main model used to
 * be retried 3 × 2 minutes before falling back — up to six minutes of nothing.
 */
const gemini = (name, modelSetting, position, { timeoutMs, maxTries }) => http(G, name, {
  method: 'POST',
  url: `=https://generativelanguage.googleapis.com/v1beta/models/{{ $('Prepare job').first().json.config.${modelSetting} }}:generateContent`,
  authentication: 'genericCredentialType',
  genericAuthType: 'httpHeaderAuth',
  sendBody: true,
  specifyBody: 'json',
  jsonBody: "={{ JSON.stringify($('Prepare job').first().json.geminiRequest) }}",
  options: { timeout: timeoutMs },
}, position, {
  credentials: CREDENTIALS.gemini,
  onError: 'continueErrorOutput',
  ...(maxTries > 1 ? { retryOnFail: true, maxTries, waitBetweenTries: 5000 } : {}),
});

/** Loop Over Items: output 0 = done (everything fed back), output 1 = the next item. */
const loop = (wf, name, position) => node(wf, name, 'n8n-nodes-base.splitInBatches', 3, position, { batchSize: 1, options: {} });

const generate = workflow('tvlGenerate00001', 'TravelApp - Generate tour promo', [
  sticky(G, 'About', [
    '## TravelApp - Generate tour promo',
    'Triggered by the .NET API (`POST /webhook/generate-tour-promo`, HMAC-signed).',
    'Gemini writes 3 concepts and the itinerary\'s stops in travel order -> Pixabay videos + photos per stop (exact place, then a broad fallback) and the agency\'s own library, all ranked against each stop by Gemini embeddings (off-topic results dropped) -> Reels follow the stops (video clips, best match or photos) -> Remotion renders into media storage -> signed callback to `/api/webhooks/n8n/content-ready` (draft posts).',
    'Any failing step reports `succeeded: false`, so the campaign becomes **Failed** (retryable) instead of hanging.',
    '**AI footage** (opt-in, paid): Gemini Omni Flash makes the clips the backend reserved; stock fills the rest and replaces failed clips. Made clips are reported so the API can bill them against the monthly allowance and add them to the media library.',
    'Code nodes are generated from `n8n/src` - edit there and rebuild.',
  ].join('\n\n'), [-40, -260], 560, 300),
  webhook(G, 'Webhook: generate', 'generate-tour-promo', [0, 320]),
  code(G, 'Verify signature', ['shared/verify-signature.js'], [220, 320]),
  ifSignatureValid(G, 'Signature valid?', [440, 320]),
  respond(G, 'Respond 202', 202, { accepted: true }, [660, 220]),
  respond(G, 'Respond 401', 401, { error: 'invalid signature' }, [660, 440]),
  code(G, 'Prepare job', ['generate/prepare-job.js'], [880, 220]),
  ifTrue(G, 'Own AI model?', "={{ $('Prepare job').first().json.job.useOwnModelForCopy === true }}", [990, 220]),
  code(G, 'Sign AI request', ['generate/ai-request.js', 'shared/sign-ai-request.js'], [1100, 20]),
  ownModelCall(G, 'Your AI model: concepts', [1320, 20], 180000, 'continueErrorOutput'),
  gemini('Gemini: concepts', 'geminiModel', [1100, 220], { timeoutMs: 30000, maxTries: 1 }),
  gemini('Gemini: fallback model', 'geminiFallbackModel', [1100, 440], { timeoutMs: 90000, maxTries: 3 }),
  code(G, 'Split concepts', ['generate/split-concepts.js'], [1320, 220], { onError: 'continueErrorOutput' }),
  // AI footage (paid, opt-in): Omni clips per concept → download → renderer normalizes them into
  // the agency's media folder. Every step continues on failure: stock replaces missing clips.
  ifTrue(G, 'AI footage?',
    "={{ $('Prepare job').first().json.job.sourcing?.mode === 'AiGenerated' && ($('Prepare job').first().json.job.sourcing?.ai?.clipsPerConcept ?? 0) > 0 }}",
    [1320, 0]),
  code(G, 'AI clip prompts', ['generate/ai-clip-prompts.js'], [1540, -120], { executeOnce: true }),
  http(G, 'Omni: generate clip', {
    method: 'POST',
    url: 'https://generativelanguage.googleapis.com/v1beta/interactions',
    authentication: 'genericCredentialType',
    genericAuthType: 'httpHeaderAuth',
    sendBody: true,
    specifyBody: 'json',
    jsonBody: '={{ JSON.stringify($json.omniRequest) }}',
    options: {
      timeout: 300000, // synchronous generation: a few seconds of video can take minutes
      batching: { batch: { batchSize: 2, batchInterval: 1000 } },
    },
  // No retries: generation is billed and not idempotent; a timed-out call may still have made (and
  // charged for) the clip, so a retry could pay twice. A failed clip is simply replaced by stock.
  }, [1760, -120], { credentials: CREDENTIALS.gemini, onError: 'continueRegularOutput' }),
  code(G, 'AI clip results', ['generate/ai-clip-results.js'], [1980, -120]),
  http(G, 'Download clip', {
    url: '={{ $json.uri }}',
    authentication: 'genericCredentialType',
    genericAuthType: 'httpHeaderAuth',
    options: { timeout: 120000, response: { response: { responseFormat: 'file', outputPropertyName: 'data' } } },
  }, [2200, -120], { credentials: CREDENTIALS.gemini, onError: 'continueRegularOutput', retryOnFail: true, maxTries: 4, waitBetweenTries: 5000 }),
  http(G, 'Store clip', {
    method: 'POST',
    url: "={{ $('Prepare job').first().json.config.rendererUrl }}/ai-clips",
    sendQuery: true,
    queryParameters: {
      parameters: [
        { name: 'agencyId', value: "={{ $('Prepare job').first().json.job.agencyId }}" },
        { name: 'clipId', value: "={{ $('AI clip results').all()[$itemIndex].json.clipId }}" },
      ],
    },
    sendBody: true,
    contentType: 'binaryData',
    inputDataFieldName: 'data',
    options: { timeout: 180000, batching: { batch: { batchSize: 1, batchInterval: 0 } } },
  }, [2420, -120], { onError: 'continueRegularOutput' }),
  // Footage follows the itinerary: one search per stop (exact place + broad fallback), on Pixabay
  // videos and photos; every result and library item is then ranked against its stop by meaning.
  // "My media only" never uses stock: skip the searches (Pixabay quota, embeddings) and rank the library.
  ifTrue(G, 'Stock needed?', "={{ ($('Prepare job').first().json.job.sourcing?.mode ?? 'StockOnly') !== 'UserOnly' }}", [1430, 400]),
  code(G, 'Stock queries', ['generate/stock-queries.js'], [1540, 220], { executeOnce: true }),
  http(G, 'Pixabay videos', {
    url: 'https://pixabay.com/api/videos/',
    authentication: 'genericCredentialType',
    genericAuthType: 'httpQueryAuth',
    sendQuery: true,
    queryParameters: {
      parameters: [
        { name: 'q', value: '={{ $json.query }}' },
        { name: 'video_type', value: 'film' },
        { name: 'safesearch', value: 'true' },
        { name: 'per_page', value: "={{ Math.max(3, $('Prepare job').first().json.config.stockPerQuery) }}" },
      ],
    },
    // Pixabay allows 100 requests a minute per key: pace them, and retry a refused (429) search.
    options: { timeout: 30000, batching: { batch: { batchSize: 3, batchInterval: 1000 } } },
  }, [1760, 220], { credentials: CREDENTIALS.pixabay, onError: 'continueRegularOutput', retryOnFail: true, maxTries: 4, waitBetweenTries: 5000 }),
  http(G, 'Pixabay photos', {
    url: 'https://pixabay.com/api/',
    authentication: 'genericCredentialType',
    genericAuthType: 'httpQueryAuth',
    sendQuery: true,
    queryParameters: {
      parameters: [
        // By index: the previous node's items are video results, aligned with the searches.
        { name: 'q', value: "={{ $('Stock queries').all()[$itemIndex].json.query }}" },
        { name: 'image_type', value: 'photo' },
        { name: 'min_width', value: '1080' },
        { name: 'safesearch', value: 'true' },
        { name: 'per_page', value: "={{ Math.max(3, $('Prepare job').first().json.config.stockPerQuery) }}" },
      ],
    },
    options: { timeout: 30000, batching: { batch: { batchSize: 3, batchInterval: 1000 } } },
  }, [1980, 220], { credentials: CREDENTIALS.pixabay, onError: 'continueRegularOutput', retryOnFail: true, maxTries: 4, waitBetweenTries: 5000 }),
  code(G, 'Rank requests', ['generate/rank-requests.js'], [2200, 220], { executeOnce: true }),
  geminiCall(G, 'Gemini: embed stock',
    "=https://generativelanguage.googleapis.com/v1beta/models/{{ $('Prepare job').first().json.config.embeddingModel }}:batchEmbedContents",
    '={{ JSON.stringify($json.embedRequest) }}',
    [2420, 220],
    { onError: 'continueRegularOutput' }), // without vectors, ranking falls back to word matches
  code(G, 'Assemble render jobs', ['generate/assemble-render-jobs.js'], [2640, 220], { onError: 'continueErrorOutput' }),
  // One render at a time (CPU-bound); after each, the post goes to the API so the studio shows it
  // right away instead of waiting for the whole round.
  loop(G, 'Render each', [2860, 220]),
  code(G, 'Current job', ['generate/current-job.js'], [3080, 420]),
  http(G, 'Render video', {
    method: 'POST',
    url: "={{ $('Prepare job').first().json.config.rendererUrl }}/renders",
    sendBody: true,
    specifyBody: 'json',
    jsonBody: '={{ JSON.stringify($json.renderRequest) }}',
    options: { timeout: 900000 }, // a 9:16 render on a small VPS takes minutes
  }, [3300, 420], { onError: 'continueRegularOutput' }),
  code(G, 'Post callback', ['generate/post-from-render.js', 'generate/post-callback.js'], [3520, 420]),
  code(G, 'Sign post', ['shared/sign-callback.js'], [3740, 420]),
  // Not fatal: the final callback repeats every post.
  { ...signedCallback(G, 'POST post-ready', '/api/webhooks/n8n/post-ready', 'Prepare job', [3960, 420]), onError: 'continueRegularOutput' },
  code(G, 'Keep render result', ['generate/keep-render.js'], [4180, 420]),
  code(G, 'Build callback', ['generate/ai-clip-summary.js', 'generate/post-from-render.js', 'generate/build-callback.js'], [3080, 120]),
  code(G, 'Report failure', ['generate/ai-clip-summary.js', 'generate/report-failure.js'], [3080, 640]),
  code(G, 'Sign callback', ['shared/sign-callback.js'], [3300, 120]),
  signedCallback(G, 'POST content-ready', '/api/webhooks/n8n/content-ready', 'Prepare job', [3520, 120]),
], [
  ['Webhook: generate', 'Verify signature'],
  ['Verify signature', 'Signature valid?'],
  ['Signature valid?', 'Respond 202', 0],
  ['Signature valid?', 'Respond 401', 1],
  ['Respond 202', 'Prepare job'],
  ['Prepare job', 'Own AI model?'],
  ['Own AI model?', 'Sign AI request', 0],
  ['Own AI model?', 'Gemini: concepts', 1],
  ['Sign AI request', 'Your AI model: concepts'],
  ['Your AI model: concepts', 'Split concepts', 0],
  ['Your AI model: concepts', 'Report failure', 1],
  ['Gemini: concepts', 'Split concepts', 0],
  ['Gemini: concepts', 'Gemini: fallback model', 1],
  ['Gemini: fallback model', 'Split concepts', 0],
  ['Gemini: fallback model', 'Report failure', 1],
  ['Split concepts', 'AI footage?', 0],
  ['Split concepts', 'Report failure', 1],
  ['AI footage?', 'AI clip prompts', 0],
  ['AI footage?', 'Stock needed?', 1],
  ['AI clip prompts', 'Omni: generate clip'],
  ['Omni: generate clip', 'AI clip results'],
  ['AI clip results', 'Download clip'],
  ['Download clip', 'Store clip'],
  ['Store clip', 'Stock needed?'],
  ['Stock needed?', 'Stock queries', 0],
  ['Stock needed?', 'Rank requests', 1],
  ['Stock queries', 'Pixabay videos'],
  ['Pixabay videos', 'Pixabay photos'],
  ['Pixabay photos', 'Rank requests'],
  ['Rank requests', 'Gemini: embed stock'],
  ['Gemini: embed stock', 'Assemble render jobs'],
  ['Assemble render jobs', 'Render each', 0],
  ['Assemble render jobs', 'Report failure', 1],
  ['Render each', 'Build callback', 0],
  ['Render each', 'Current job', 1],
  ['Current job', 'Render video'],
  ['Render video', 'Post callback'],
  ['Post callback', 'Sign post'],
  ['Sign post', 'POST post-ready'],
  ['POST post-ready', 'Keep render result'],
  ['Keep render result', 'Render each'],
  ['Build callback', 'Sign callback'],
  ['Report failure', 'Sign callback'],
  ['Sign callback', 'POST content-ready'],
], { saveDataSuccessExecution: 'all', saveDataErrorExecution: 'all' });

// ── Path B: Meta publishing & ads ─────────────────────────────────────────────

const P = 'publish';
const metaStep = (name, file, position) =>
  code(P, name, ['publish/graph-helpers.js', file], position, { onError: 'continueErrorOutput' });

const publish = workflow('tvlPublish000001', 'TravelApp - Publish to Meta', [
  sticky(P, 'About', [
    '## TravelApp - Publish to Meta',
    'Triggered by the .NET API on approval (`POST /webhook/publish-to-meta`, HMAC-signed).',
    'Facebook + Instagram organic post (Reel, image post, carousel or story) and/or a Marketing API ad for Reels and image posts. **Ads are created PAUSED** - activate them in Ads Manager.',
    'Each channel records its own result/error; the signed callback goes to `/api/webhooks/n8n/publish-result`.',
    'The payload carries a decrypted Meta token, so successful executions are **not saved** (workflow settings).',
  ].join('\n\n'), [-40, 0], 560, 260),
  webhook(P, 'Webhook: publish', 'publish-to-meta', [0, 340]),
  code(P, 'Verify signature', ['shared/verify-signature.js'], [220, 340]),
  ifSignatureValid(P, 'Signature valid?', [440, 340]),
  respond(P, 'Respond 202', 202, { accepted: true }, [660, 240]),
  respond(P, 'Respond 401', 401, { error: 'invalid signature' }, [660, 460]),
  code(P, 'Prepare publish', ['publish/prepare-publish.js'], [880, 240]),
  metaStep('Resolve Page token', 'publish/resolve-page-token.js', [1100, 240]),
  metaStep('Facebook post', 'publish/publish-facebook.js', [1320, 240]),
  metaStep('Instagram post', 'publish/publish-instagram.js', [1540, 240]),
  metaStep('Paid ad (paused)', 'publish/create-ad.js', [1760, 240]),
  code(P, 'Build result', ['publish/build-result.js'], [1980, 240]),
  code(P, 'Report failure', ['publish/report-failure.js'], [1980, 500]),
  code(P, 'Sign callback', ['shared/sign-callback.js'], [2200, 360]),
  signedCallback(P, 'POST publish-result', '/api/webhooks/n8n/publish-result', 'Prepare publish', [2420, 360]),
], [
  ['Webhook: publish', 'Verify signature'],
  ['Verify signature', 'Signature valid?'],
  ['Signature valid?', 'Respond 202', 0],
  ['Signature valid?', 'Respond 401', 1],
  ['Respond 202', 'Prepare publish'],
  ['Prepare publish', 'Resolve Page token'],
  ['Resolve Page token', 'Facebook post', 0],
  ['Resolve Page token', 'Report failure', 1],
  ['Facebook post', 'Instagram post', 0],
  ['Facebook post', 'Report failure', 1],
  ['Instagram post', 'Paid ad (paused)', 0],
  ['Instagram post', 'Report failure', 1],
  ['Paid ad (paused)', 'Build result', 0],
  ['Paid ad (paused)', 'Report failure', 1],
  ['Build result', 'Sign callback'],
  ['Report failure', 'Sign callback'],
  ['Sign callback', 'POST publish-result'],
], { saveDataSuccessExecution: 'none', saveDataErrorExecution: 'all' });

// ── Path C: media-library processing ──────────────────────────────────────────

const M = 'media';

const media = workflow('tvlMedia00000001', 'TravelApp - Process media upload', [
  sticky(M, 'About', [
    '## TravelApp - Process media upload',
    'Triggered by the .NET API after an upload (`POST /webhook/process-media`, HMAC-signed).',
    'Renderer normalizes the file (H.264 <=1920px, poster, sample frames) -> Gemini vision suggests tags + description -> Gemini embedding -> signed callback to `/api/webhooks/n8n/media-processed`.',
    'Gemini steps are optional: if they fail the asset is still Ready with the agency\'s own tags. A renderer failure marks it **Failed** (retryable).',
  ].join('\n\n'), [-40, 0], 560, 260),
  webhook(M, 'Webhook: process media', 'process-media', [0, 340]),
  code(M, 'Verify signature', ['shared/verify-signature.js'], [220, 340]),
  ifSignatureValid(M, 'Signature valid?', [440, 340]),
  respond(M, 'Respond 202', 202, { accepted: true }, [660, 240]),
  respond(M, 'Respond 401', 401, { error: 'invalid signature' }, [660, 460]),
  code(M, 'Prepare media', ['media/prepare-media.js'], [880, 240]),
  http(M, 'Process media', {
    method: 'POST',
    url: "={{ $('Prepare media').first().json.config.rendererUrl }}/media/process",
    sendBody: true,
    specifyBody: 'json',
    jsonBody: '={{ JSON.stringify($json.processRequest) }}',
    options: { timeout: 900000 }, // long clips take minutes to re-encode on a small VPS
  }, [1100, 240], { onError: 'continueErrorOutput' }),
  code(M, 'Build vision request', ['media/build-vision-request.js'], [1320, 240]),
  ifTrue(M, 'Own AI model?', "={{ $('Prepare media').first().json.job.useOwnModelForTagging === true }}", [1430, 240]),
  code(M, 'Sign AI request', ['media/ai-request.js', 'shared/sign-ai-request.js'], [1540, 40]),
  // Optional like the built-in tagging: on failure the asset is still Ready with the agency's tags.
  ownModelCall(M, 'Your AI model: tag media', [1760, 40], 90000, 'continueRegularOutput'),
  geminiCall(M, 'Gemini: tag media',
    "=https://generativelanguage.googleapis.com/v1beta/models/{{ $('Prepare media').first().json.config.geminiModel }}:generateContent",
    '={{ JSON.stringify($json.visionRequest) }}',
    [1540, 240],
    { onError: 'continueErrorOutput' }),
  // Free tier often answers 503 "high demand"; the lite model usually still has capacity.
  geminiCall(M, 'Gemini: tag media (fallback)',
    "=https://generativelanguage.googleapis.com/v1beta/models/{{ $('Prepare media').first().json.config.geminiFallbackModel }}:generateContent",
    "={{ JSON.stringify($('Build vision request').first().json.visionRequest) }}",
    [1540, 440],
    { onError: 'continueRegularOutput' }),
  code(M, 'Build embed request', ['media/build-embed-request.js'], [1760, 240]),
  geminiCall(M, 'Gemini: embed media',
    "=https://generativelanguage.googleapis.com/v1beta/models/{{ $('Prepare media').first().json.config.embeddingModel }}:embedContent",
    '={{ JSON.stringify($json.embedRequest) }}',
    [1980, 240],
    { onError: 'continueRegularOutput' }),
  code(M, 'Build callback', ['media/build-callback.js'], [2200, 240]),
  code(M, 'Report failure', ['media/report-failure.js'], [2200, 480]),
  code(M, 'Sign callback', ['shared/sign-callback.js'], [2420, 360]),
  signedCallback(M, 'POST media-processed', '/api/webhooks/n8n/media-processed', 'Prepare media', [2640, 360]),
], [
  ['Webhook: process media', 'Verify signature'],
  ['Verify signature', 'Signature valid?'],
  ['Signature valid?', 'Respond 202', 0],
  ['Signature valid?', 'Respond 401', 1],
  ['Respond 202', 'Prepare media'],
  ['Prepare media', 'Process media'],
  ['Process media', 'Build vision request', 0],
  ['Process media', 'Report failure', 1],
  ['Build vision request', 'Own AI model?'],
  ['Own AI model?', 'Sign AI request', 0],
  ['Own AI model?', 'Gemini: tag media', 1],
  ['Sign AI request', 'Your AI model: tag media'],
  ['Your AI model: tag media', 'Build embed request'],
  ['Gemini: tag media', 'Build embed request', 0],
  ['Gemini: tag media', 'Gemini: tag media (fallback)', 1],
  ['Gemini: tag media (fallback)', 'Build embed request'],
  ['Build embed request', 'Gemini: embed media'],
  ['Gemini: embed media', 'Build callback'],
  ['Build callback', 'Sign callback'],
  ['Report failure', 'Sign callback'],
  ['Sign callback', 'POST media-processed'],
  // Frames are large base64 blobs: keep only failed executions.
], { saveDataSuccessExecution: 'none', saveDataErrorExecution: 'all' });

// ── Path E: read a sample post's style ────────────────────────────────────────

const S = 'sample';

const sample = workflow('tvlSample0000001', 'TravelApp - Analyze sample post', [
  sticky(S, 'About', [
    '## TravelApp - Analyze sample post',
    'Triggered by the .NET API after an agency uploads an example post (`POST /webhook/analyze-sample`, HMAC-signed).',
    'Renderer samples frames (and counts cuts in a video) -> Gemini vision (or the agency\'s own model) describes the style: notes, text amount, pace, music mood -> signed callback to `/api/webhooks/n8n/sample-analyzed`. New posts of that format follow the style, never the facts.',
  ].join('\n\n'), [-40, 0], 560, 240),
  webhook(S, 'Webhook: analyze sample', 'analyze-sample', [0, 340]),
  code(S, 'Verify signature', ['shared/verify-signature.js'], [220, 340]),
  ifSignatureValid(S, 'Signature valid?', [440, 340]),
  respond(S, 'Respond 202', 202, { accepted: true }, [660, 240]),
  respond(S, 'Respond 401', 401, { error: 'invalid signature' }, [660, 460]),
  code(S, 'Prepare sample', ['sample/prepare-sample.js'], [880, 240]),
  http(S, 'Sample frames', {
    method: 'POST',
    url: "={{ $('Prepare sample').first().json.config.rendererUrl }}/samples/frames",
    sendBody: true,
    specifyBody: 'json',
    jsonBody: '={{ JSON.stringify($json.framesRequest) }}',
    options: { timeout: 300000 },
  }, [1100, 240], { onError: 'continueErrorOutput' }),
  code(S, 'Build vision request', ['sample/build-vision-request.js'], [1320, 240]),
  ifTrue(S, 'Own AI model?', "={{ $('Prepare sample').first().json.job.useOwnModel === true }}", [1430, 240]),
  code(S, 'Sign AI request', ['sample/ai-request.js', 'shared/sign-ai-request.js'], [1540, 40]),
  ownModelCall(S, 'Your AI model: read sample', [1760, 40], 90000, 'continueRegularOutput'),
  // Main model: one short try; the lite model takes over with retries (as in generation).
  geminiCall(S, 'Gemini: read sample',
    "=https://generativelanguage.googleapis.com/v1beta/models/{{ $('Prepare sample').first().json.config.geminiModel }}:generateContent",
    '={{ JSON.stringify($json.visionRequest) }}',
    [1540, 240],
    { onError: 'continueErrorOutput', maxTries: 1, retryOnFail: false }, 30000),
  geminiCall(S, 'Gemini: read sample (fallback)',
    "=https://generativelanguage.googleapis.com/v1beta/models/{{ $('Prepare sample').first().json.config.geminiFallbackModel }}:generateContent",
    "={{ JSON.stringify($('Build vision request').first().json.visionRequest) }}",
    [1540, 440],
    { onError: 'continueRegularOutput' }, 90000),
  code(S, 'Build callback', ['sample/build-callback.js'], [1980, 240]),
  code(S, 'Report failure', ['sample/report-failure.js'], [1980, 480]),
  code(S, 'Sign callback', ['shared/sign-callback.js'], [2200, 360]),
  signedCallback(S, 'POST sample-analyzed', '/api/webhooks/n8n/sample-analyzed', 'Prepare sample', [2420, 360]),
], [
  ['Webhook: analyze sample', 'Verify signature'],
  ['Verify signature', 'Signature valid?'],
  ['Signature valid?', 'Respond 202', 0],
  ['Signature valid?', 'Respond 401', 1],
  ['Respond 202', 'Prepare sample'],
  ['Prepare sample', 'Sample frames'],
  ['Sample frames', 'Build vision request', 0],
  ['Sample frames', 'Report failure', 1],
  ['Build vision request', 'Own AI model?'],
  ['Own AI model?', 'Sign AI request', 0],
  ['Own AI model?', 'Gemini: read sample', 1],
  ['Sign AI request', 'Your AI model: read sample'],
  ['Your AI model: read sample', 'Build callback'],
  ['Gemini: read sample', 'Build callback', 0],
  ['Gemini: read sample', 'Gemini: read sample (fallback)', 1],
  ['Gemini: read sample (fallback)', 'Build callback'],
  ['Build callback', 'Sign callback'],
  ['Report failure', 'Sign callback'],
  ['Sign callback', 'POST sample-analyzed'],
  // Frames are large base64 blobs: keep only failed executions.
], { saveDataSuccessExecution: 'none', saveDataErrorExecution: 'all' });

// ── Path D: draft a tour from free text (synchronous) ─────────────────────────

const D = 'draft';

const draftGemini = (name, modelSetting, position, onError) => geminiCall(D, name,
  `=https://generativelanguage.googleapis.com/v1beta/models/{{ $('Prepare draft').first().json.config.${modelSetting} }}:generateContent`,
  "={{ JSON.stringify($('Prepare draft').first().json.geminiRequest) }}",
  position,
  { onError, maxTries: 1, retryOnFail: false }, // the user is waiting: fail fast to the fallback
  40000);

const draft = workflow('tvlDraftTour0001', 'TravelApp - Draft tour from text', [
  sticky(D, 'About', [
    '## TravelApp - Draft tour from text',
    'Called synchronously by the .NET API (`POST /webhook/draft-tour`, HMAC-signed); answers with `{ draft }` (200) or `{ error }` (422).',
    'Gemini extracts title, destination, days, price, itinerary and highlights from the agency\'s notes. The user reviews the draft before generating.',
  ].join('\n\n'), [-40, 0], 560, 220),
  webhook(D, 'Webhook: draft tour', 'draft-tour', [0, 340]),
  code(D, 'Verify signature', ['shared/verify-signature.js'], [220, 340]),
  ifSignatureValid(D, 'Signature valid?', [440, 340]),
  respond(D, 'Respond 401', 401, { error: 'invalid signature' }, [660, 520]),
  code(D, 'Prepare draft', ['draft/prepare-draft.js'], [660, 240]),
  ifTrue(D, 'Own AI model?', "={{ $('Prepare draft').first().json.job.useOwnModel === true }}", [770, 240]),
  code(D, 'Sign AI request', ['draft/ai-request.js', 'shared/sign-ai-request.js'], [880, 40]),
  ownModelCall(D, 'Your AI model: draft', [1100, 40], 70000, 'continueErrorOutput'),
  draftGemini('Gemini: draft', 'geminiModel', [880, 240], 'continueErrorOutput'),
  draftGemini('Gemini: fallback model', 'geminiFallbackModel', [880, 440], 'continueErrorOutput'),
  code(D, 'Parse draft', ['draft/parse-draft.js'], [1100, 240], { onError: 'continueErrorOutput' }),
  node(D, 'Respond draft', 'n8n-nodes-base.respondToWebhook', 1.1, [1320, 240], {
    respondWith: 'json',
    responseBody: '={{ JSON.stringify({ draft: $json.draft }) }}',
    options: { responseCode: 200 },
  }),
  node(D, 'Respond error', 'n8n-nodes-base.respondToWebhook', 1.1, [1320, 460], {
    respondWith: 'json',
    // `detail` (the upstream error) is logged by the API, not shown to the user.
    // An own-model error already says what to fix ("Your AI …"): pass it on; the API keeps only that sentence.
    responseBody: "={{ (() => { const raw = String($json.error?.message ?? '') + ' ' + String($json.error?.description ?? $json.error ?? ''); return JSON.stringify({ error: raw.includes('Your AI') ? raw.slice(0, 1000) : 'The AI is busy or could not read these notes. Try again in a minute, or fill the form yourself.', detail: raw.slice(0, 500) }); })() }}",
    options: { responseCode: 422 },
  }),
], [
  ['Webhook: draft tour', 'Verify signature'],
  ['Verify signature', 'Signature valid?'],
  ['Signature valid?', 'Prepare draft', 0],
  ['Signature valid?', 'Respond 401', 1],
  ['Prepare draft', 'Own AI model?'],
  ['Own AI model?', 'Sign AI request', 0],
  ['Own AI model?', 'Gemini: draft', 1],
  ['Sign AI request', 'Your AI model: draft'],
  ['Your AI model: draft', 'Parse draft', 0],
  ['Your AI model: draft', 'Respond error', 1],
  ['Gemini: draft', 'Parse draft', 0],
  ['Gemini: draft', 'Gemini: fallback model', 1],
  ['Gemini: fallback model', 'Parse draft', 0],
  ['Gemini: fallback model', 'Respond error', 1],
  ['Parse draft', 'Respond draft', 0],
  ['Parse draft', 'Respond error', 1],
], { saveDataSuccessExecution: 'none', saveDataErrorExecution: 'all' });

// ── Render drafts a connected tool wrote ──────────────────────────────────────

const R = 'render-drafts';
const renderDrafts = workflow('tvlRenderDrafts1', 'TravelApp - Render drafts from a connected tool', [
  sticky(R, 'About', [
    '## TravelApp - Render drafts from a connected tool',
    'Triggered by the .NET API (`POST /webhook/render-drafts`, HMAC-signed) when a connected tool (Claude, Cursor, Codex…) sends finished posts.',
    'The backend already built every renderer request (brand kit, the chosen library media, the tool\'s words): no AI copy, no stock search. Each job renders in turn -> `post-ready` (the studio shows it at once) -> `content-ready` at the end, exactly like the generation workflow.',
    'Code nodes are generated from `n8n/src` - edit there and rebuild.',
  ].join('\n\n'), [-40, -200], 560, 240),
  webhook(R, 'Webhook: render drafts', 'render-drafts', [0, 320]),
  code(R, 'Verify signature', ['shared/verify-signature.js'], [220, 320]),
  ifSignatureValid(R, 'Signature valid?', [440, 320]),
  respond(R, 'Respond 202', 202, { accepted: true }, [660, 220]),
  respond(R, 'Respond 401', 401, { error: 'invalid signature' }, [660, 440]),
  code(R, 'Prepare job', ['render-drafts/prepare-job.js'], [880, 220]),
  // Named like the generation step: build-callback.js reads the jobs from this node.
  code(R, 'Assemble render jobs', ['render-drafts/render-jobs.js'], [1100, 220], { onError: 'continueErrorOutput' }),
  loop(R, 'Render each', [1320, 220]),
  code(R, 'Current job', ['generate/current-job.js'], [1540, 420]),
  http(R, 'Render video', {
    method: 'POST',
    url: "={{ $('Prepare job').first().json.config.rendererUrl }}/renders",
    sendBody: true,
    specifyBody: 'json',
    jsonBody: '={{ JSON.stringify($json.renderRequest) }}',
    options: { timeout: 900000 },
  }, [1760, 420], { onError: 'continueRegularOutput' }),
  code(R, 'Post callback', ['generate/post-from-render.js', 'generate/post-callback.js'], [1980, 420]),
  code(R, 'Sign post', ['shared/sign-callback.js'], [2200, 420]),
  { ...signedCallback(R, 'POST post-ready', '/api/webhooks/n8n/post-ready', 'Prepare job', [2420, 420]), onError: 'continueRegularOutput' },
  code(R, 'Keep render result', ['generate/keep-render.js'], [2640, 420]),
  code(R, 'Build callback', ['generate/ai-clip-summary.js', 'generate/post-from-render.js', 'generate/build-callback.js'], [1540, 120]),
  code(R, 'Report failure', ['render-drafts/report-failure.js'], [1540, 640]),
  code(R, 'Sign callback', ['shared/sign-callback.js'], [1760, 120]),
  signedCallback(R, 'POST content-ready', '/api/webhooks/n8n/content-ready', 'Prepare job', [1980, 120]),
], [
  ['Webhook: render drafts', 'Verify signature'],
  ['Verify signature', 'Signature valid?'],
  ['Signature valid?', 'Respond 202', 0],
  ['Signature valid?', 'Respond 401', 1],
  ['Respond 202', 'Prepare job'],
  ['Prepare job', 'Assemble render jobs'],
  ['Assemble render jobs', 'Render each', 0],
  ['Assemble render jobs', 'Report failure', 1],
  ['Render each', 'Build callback', 0],
  ['Render each', 'Current job', 1],
  ['Current job', 'Render video'],
  ['Render video', 'Post callback'],
  ['Post callback', 'Sign post'],
  ['Sign post', 'POST post-ready'],
  ['POST post-ready', 'Keep render result'],
  ['Keep render result', 'Render each'],
  ['Build callback', 'Sign callback'],
  ['Report failure', 'Sign callback'],
  ['Sign callback', 'POST content-ready'],
], { saveDataSuccessExecution: 'all', saveDataErrorExecution: 'all' });

// ── Output ────────────────────────────────────────────────────────────────────

// Code nodes run as an async function body (top-level await/return), so compile them that way.
const AsyncFunction = Object.getPrototypeOf(async () => {}).constructor;
for (const wf of [generate, publish, media, draft, sample, renderDrafts]) {
  for (const n of wf.nodes.filter((n) => n.type === 'n8n-nodes-base.code')) {
    try {
      new AsyncFunction(n.parameters.jsCode);
    } catch (error) {
      throw new Error(`${wf.name} -> "${n.name}": ${error.message}`);
    }
  }
}

mkdirSync(new URL('./workflows/', import.meta.url), { recursive: true });
for (const [file, wf] of [['generate-tour-promo.json', generate], ['publish-to-meta.json', publish], ['process-media.json', media], ['draft-tour.json', draft], ['analyze-sample.json', sample], ['render-drafts.json', renderDrafts]]) {
  writeFileSync(new URL(`./workflows/${file}`, import.meta.url), JSON.stringify(wf, null, 2) + '\n');
  console.log(`wrote workflows/${file} (${wf.nodes.length} nodes)`);
}
