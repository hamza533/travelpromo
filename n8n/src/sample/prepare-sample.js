// Job payload from the backend (a sample post to read) + settings.
const job = $input.first().json.payload;

// ── Settings — edit here ──────────────────────────────────────────────────────
const config = {
  geminiModel: 'gemini-flash-latest',
  geminiFallbackModel: 'gemini-flash-lite-latest',
  rendererUrl: $env.TRAVELAPP_RENDERER_URL || 'http://renderer:3100',
  backendUrl: $env.TRAVELAPP_BACKEND_URL || 'http://backend:5000',
};

const framesRequest = {
  agencyId: job.agencyId,
  sampleId: job.sampleId,
  mediaType: job.mediaType,
  relativePaths: job.relativePaths,
};

return [{ json: { job, config, framesRequest } }];
