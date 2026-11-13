// Parses Gemini's tags/description (tolerating a failed call) and builds the embedding request
// from everything known about the asset, so even untagged uploads get a usable vector.
const { job, config } = $('Prepare media').first().json;
const response = $input.first().json;

let analysis = { tags: [], description: null, error: null };
if (response.error) {
  const e = response.error;
  analysis.error = `vision: ${typeof e === 'string' ? e : [e.message, e.description].filter(Boolean).join(' - ') || 'failed'}`.slice(0, 500);
} else {
  const text = (response.candidates?.[0]?.content?.parts ?? []).map((p) => p.text ?? '').join('');
  try {
    const parsed = JSON.parse(text);
    analysis.tags = (Array.isArray(parsed.tags) ? parsed.tags : [])
      .map((t) => String(t).trim().toLowerCase())
      .filter((t) => t && t.length <= 30)
      .slice(0, 12);
    analysis.description = String(parsed.description ?? '').trim().slice(0, 300) || null;
  } catch {
    analysis.error = 'Gemini vision returned invalid JSON';
  }
}

const text = [job.title, ...(job.tags ?? []), ...analysis.tags, analysis.description].filter(Boolean).join(', ');
const embedRequest = {
  model: `models/${config.embeddingModel}`,
  content: { parts: [{ text }] },
  taskType: 'RETRIEVAL_DOCUMENT',
  outputDimensionality: config.embeddingDimensions,
};

return [{ json: { analysis, embedRequest } }];
