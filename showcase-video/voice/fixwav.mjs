// Gemini 3.8 TTS returns a complete WAV, which tts.mjs wrapped in a second header (a ~1 ms click at the start).
// This unwraps any doubly wrapped file in place, keeping the inner header's format.
import fs from 'node:fs';
for (const p of process.argv.slice(2)) {
  const b = fs.readFileSync(p);
  if (b.toString('latin1', 44, 48) !== 'RIFF') { console.log('ok      ', p); continue; }
  const inner = b.subarray(44);
  const fmt = inner.indexOf('fmt '), data = inner.indexOf('data');
  console.log('unwrap  ', p, 'rate', inner.readUInt32LE(fmt + 12), 'ch', inner.readUInt16LE(fmt + 10), 'bits', inner.readUInt16LE(fmt + 22));
  const size = Math.min(inner.readUInt32LE(data + 4) >>> 0, inner.length - data - 8);
  const out = Buffer.concat([inner.subarray(0, data + 8), inner.subarray(data + 8, data + 8 + size)]);
  out.writeUInt32LE(out.length - 8, 4); out.writeUInt32LE(size, data + 4);
  fs.writeFileSync(p, out);
}
