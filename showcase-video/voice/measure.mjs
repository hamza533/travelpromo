// Prints each narration file's length, leading/trailing silence and peak, and writes vo-frames.json (speech end in frames @30fps).
import fs from 'node:fs';
const dir = process.argv[2], out = process.argv[3];
const frames = {};
for (const f of fs.readdirSync(dir).filter((n) => n.endsWith('.wav')).sort()) {
  const b = fs.readFileSync(`${dir}/${f}`); const rate = b.readUInt32LE(24); const d = b.indexOf("data") + 8; const n = (b.length - d) / 2;
  let first = -1, last = -1, peak = 0, sum = 0;
  for (let i = 0; i < n; i++) { const v = Math.abs(b.readInt16LE(d + i * 2)) / 32768; sum += v * v; if (v > peak) peak = v; if (v > 0.02) { if (first < 0) first = i; last = i; } }
  const shot = f.replace('.wav', ''); frames[shot] = Math.ceil((last / rate) * 30);
  console.log(shot.padEnd(8), 'len', (n / rate).toFixed(2), 'speech', (first / rate).toFixed(2), '->', (last / rate).toFixed(2), 'peak dB', (20 * Math.log10(peak)).toFixed(1), 'rms dB', (10 * Math.log10(sum / n)).toFixed(1));
}
fs.writeFileSync(out, JSON.stringify(frames, null, 2) + '\n');
