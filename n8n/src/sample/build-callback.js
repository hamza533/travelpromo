// What the AI noticed, for the sample-analyzed callback. Any model answer that can't be read
// reports a failure (the agency can try again or pick another file).
const { job } = $('Prepare sample').first().json;
const response = $input.first().json;

const cap = (s) => (s ? s.charAt(0).toUpperCase() + s.slice(1).toLowerCase() : null);
const pick = (value, allowed) => (allowed.includes(String(value ?? '').toLowerCase()) ? String(value).toLowerCase() : null);

let analysis = null;
let problem = null;
try {
  if (response.error) throw new Error(typeof response.error === 'string' ? response.error : (response.error.message ?? 'The AI step failed.'));
  const text = response.candidates?.[0]?.content?.parts?.map((p) => p.text ?? '').join('') ?? '';
  analysis = JSON.parse(text);
  if (!analysis?.styleNotes || !String(analysis.styleNotes).trim()) throw new Error('The AI returned no style notes.');
} catch (e) {
  problem = e.message;
}

const payload = analysis
  ? {
      sampleId: job.sampleId,
      succeeded: true,
      error: null,
      styleNotes: String(analysis.styleNotes).trim().slice(0, 1500),
      pace: cap(pick(analysis.pace, ['fast', 'medium', 'slow'])),
      textDensity: cap(pick(analysis.textDensity, ['minimal', 'moderate', 'heavy'])),
      musicMood: pick(analysis.musicMood, ['upbeat', 'cinematic', 'chill', 'epic', 'romantic']),
    }
  : { sampleId: job.sampleId, succeeded: false, error: `Couldn't read the sample's style: ${problem}`.slice(0, 2000) };

return [{ json: { payload } }];
