// Gemini text-to-speech helper. Usage:
//   node tts.mjs models                                              -> list TTS-capable models (free call)
//   node tts.mjs say <model> <voice> <out.wav> <text...>
//   node tts.mjs batch <model> <voice> <outDir> <lines.tsv> [shot...] -> record missing lines (or the named ones), paced for the free tier
// Key: GEMINI_TTS_API_KEY (narration-only project), else GOOGLE_AI_STUDIO_API_KEY; read from the env or from a
// read-only mounted /secrets/.env. Never printed.
import fs from 'node:fs';

const fromFile = (name) => {
  try {
    const line = fs.readFileSync('/secrets/.env', 'utf8').split(/\r?\n/).find((l) => l.startsWith(name + '='));
    return line?.slice(name.length + 1).trim() || undefined;
  } catch { return undefined; }
};
const key = process.env.GEMINI_TTS_API_KEY || fromFile('GEMINI_TTS_API_KEY')
  || process.env.GOOGLE_AI_STUDIO_API_KEY || fromFile('GOOGLE_AI_STUDIO_API_KEY');
if (!key) { console.error('No Gemini key found'); process.exit(1); }
const base = 'https://generativelanguage.googleapis.com/v1beta';
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const [cmd, ...args] = process.argv.slice(2);

async function say(model, voice, out, text) {
  const body = {
    contents: [{ parts: [{ text }] }],
    generationConfig: { responseModalities: ['AUDIO'], speechConfig: { voiceConfig: { prebuiltVoiceConfig: { voiceName: voice } } } },
  };
  const r = await fetch(`${base}/models/${model}:generateContent`, {
    method: 'POST', headers: { 'x-goog-api-key': key, 'content-type': 'application/json' }, body: JSON.stringify(body) });
  const raw = await r.text();
  if (!r.ok) { console.error(r.status, raw.slice(0, 400)); return { ok: false, status: r.status, body: raw }; }
  const j = JSON.parse(raw);
  const part = j.candidates?.[0]?.content?.parts?.find((p) => p.inlineData);
  if (!part) { console.error('no audio in response'); return { ok: false, status: 0, body: raw.slice(0, 400) }; }
  const pcm = Buffer.from(part.inlineData.data, 'base64');
  // Newer TTS models already return a full WAV: save it as is rather than wrapping it in a second header.
  if (pcm.toString('latin1', 0, 4) === 'RIFF') {
    fs.writeFileSync(out, pcm);
    console.log('wrote', out, 'tokens:', JSON.stringify(j.usageMetadata ?? {}));
    return { ok: true };
  }
  const rate = Number(/rate=(\d+)/.exec(part.inlineData.mimeType)?.[1] ?? 24000);
  const h = Buffer.alloc(44);
  h.write('RIFF', 0); h.writeUInt32LE(36 + pcm.length, 4); h.write('WAVE', 8); h.write('fmt ', 12);
  h.writeUInt32LE(16, 16); h.writeUInt16LE(1, 20); h.writeUInt16LE(1, 22); h.writeUInt32LE(rate, 24);
  h.writeUInt32LE(rate * 2, 28); h.writeUInt16LE(2, 32); h.writeUInt16LE(16, 34); h.write('data', 36); h.writeUInt32LE(pcm.length, 40);
  fs.writeFileSync(out, Buffer.concat([h, pcm]));
  console.log('wrote', out, (pcm.length / 2 / rate).toFixed(1) + 's', 'tokens:', JSON.stringify(j.usageMetadata ?? {}));
  return { ok: true };
}

if (cmd === 'models') {
  const r = await fetch(`${base}/models?pageSize=1000`, { headers: { 'x-goog-api-key': key } });
  const j = await r.json();
  if (!r.ok) { console.error(r.status, JSON.stringify(j).slice(0, 300)); process.exit(1); }
  for (const m of j.models) if (/tts|speech|audio/i.test(m.name)) console.log(m.name, '|', m.displayName);
} else if (cmd === 'say') {
  const [model, voice, out, ...words] = args;
  if (!(await say(model, voice, out, words.join(' '))).ok) process.exit(1);
} else if (cmd === 'batch') {
  const [model, voice, outDir, tsv, ...only] = args;
  const lines = fs.readFileSync(tsv, 'utf8').split(/\r?\n/).filter(Boolean).map((l) => l.split('\t'));
  const todo = lines.filter(([shot]) => (only.length ? only.includes(shot) : !fs.existsSync(`${outDir}/${shot}.wav`)));
  console.log('to record:', todo.map(([s]) => s).join(', ') || '(nothing)');
  for (let i = 0; i < todo.length; i++) {
    const [shot, text] = todo[i];
    let done = false;
    for (let attempt = 0; attempt < 4 && !done; attempt++) {
      const res = await say(model, voice, `${outDir}/${shot}.wav`, text);
      if (res.ok) { done = true; break; }
      if (res.status !== 429 || /PerDay/.test(res.body)) { console.error('stopping at', shot); process.exit(1); }
      const wait = Number(/"retryDelay":\s*"(\d+)s"/.exec(res.body)?.[1] ?? 30) + 3;
      console.log(`rate limited, waiting ${wait}s`);
      await sleep(wait * 1000);
    }
    if (!done) { console.error('gave up on', shot); process.exit(1); }
    if (i < todo.length - 1) await sleep(22000); // free tier: 3 requests/minute
  }
}
