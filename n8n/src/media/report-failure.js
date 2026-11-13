// Error branch (the renderer couldn't read or convert the upload): `succeeded: false` so the
// asset shows as Failed with a reason instead of processing forever.
const { job } = $('Prepare media').first().json;
const e = $input.first().json.error;

// HTTP node errors embed the renderer's escaped JSON response; keep just its message.
function concise(text) {
  const unescaped = String(text).replace(/\\"/g, '"').replace(/\\n/g, ' ');
  return /"(?:error|message)":\s*"([^"]+)"/.exec(unescaped)?.[1] ?? String(text);
}

const raw = typeof e === 'string' ? e : (e?.description ?? e?.message ?? 'Unknown error');

const payload = {
  assetId: job.assetId,
  succeeded: false,
  error: `Couldn't process this file: ${concise(raw)}`.slice(0, 2000),
};

return [{ json: { payload } }];
