// One embedding query per concept (its stock keywords + destination), batched into a single
// Gemini request. Only runs when the campaign may use the agency's own media library.
const { job, config } = $('Prepare job').first().json;
const concepts = $('Split concepts').all().map((i) => i.json);

const requests = concepts.map((c) => ({
  model: `models/${config.embeddingModel}`,
  content: { parts: [{ text: [job.destination, ...(c.searchKeywords ?? []), c.hook].filter(Boolean).join(', ') }] },
  taskType: 'RETRIEVAL_QUERY',
  outputDimensionality: config.embeddingDimensions,
}));

return [{ json: { embedRequest: { requests } } }];
