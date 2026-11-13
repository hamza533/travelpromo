// The renderer couldn't open the sample: report it so the agency can try another file.
const { job } = $('Prepare sample').first().json;
const e = $input.first().json.error;

function concise(text) {
  const unescaped = String(text).replace(/\\"/g, '"').replace(/\n/g, ' ');
  return /"(?:error|message)":\s*"([^"]+)"/.exec(unescaped)?.[1] ?? String(text);
}

const raw = typeof e === 'string' ? e : (e?.description ?? e?.message ?? 'Unknown error');
return [{ json: { payload: { sampleId: job.sampleId, succeeded: false, error: `Couldn't open this sample: ${concise(raw)}`.slice(0, 2000) } } }];
