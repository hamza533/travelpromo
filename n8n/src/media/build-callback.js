// Success callback: the renderer's normalized files + whatever AI analysis succeeded.
const { job, config } = $('Prepare media').first().json;
const processed = $('Process media').first().json;
const { analysis } = $('Build embed request').first().json;
const embedResponse = $input.first().json;

const values = embedResponse.embedding?.values;
const embedding = Array.isArray(values) && values.length === config.embeddingDimensions ? values : null;

const payload = {
  assetId: job.assetId,
  succeeded: true,
  error: null,
  width: processed.width,
  height: processed.height,
  durationSeconds: processed.durationSeconds ?? null,
  files: (processed.files ?? []).map((f) => ({
    relativePath: f.relativePath,
    contentType: f.contentType,
    role: f.role,
    width: f.width,
    height: f.height,
  })),
  aiTags: analysis.tags,
  aiDescription: analysis.description,
  embedding,
  // Logged by the API so a missing key / quota problem is visible without digging into n8n.
  aiError: [analysis.error, embedResponse.error ? `embedding: ${embedResponse.error.message ?? embedResponse.error}` : null].filter(Boolean).join('; ') || null,
};

return [{ json: { payload } }];
