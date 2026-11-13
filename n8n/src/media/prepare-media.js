// Job payload from the backend (a media-library upload) + pipeline settings.
const job = $input.first().json.payload;

// ── Settings — edit here ──────────────────────────────────────────────────────
const config = {
  geminiModel: 'gemini-flash-latest',
  geminiFallbackModel: 'gemini-flash-lite-latest',
  // Must match the generation workflow's embedding settings (scene matching compares the two).
  embeddingModel: 'gemini-embedding-001',
  embeddingDimensions: 768,
  rendererUrl: $env.TRAVELAPP_RENDERER_URL || 'http://renderer:3100',
  backendUrl: $env.TRAVELAPP_BACKEND_URL || 'http://backend:5000',
};

const processRequest = {
  agencyId: job.agencyId,
  assetId: job.assetId,
  relativePath: job.relativePath,
  type: job.type,
};

return [{ json: { job, config, processRequest } }];
