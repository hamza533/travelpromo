import fs from 'node:fs';
const b = fs.readFileSync(process.argv[2]); const n = (b.length - 44) / 2;
const le = [], be = []; for (let i = 0; i < 12; i++) { le.push(b.readInt16LE(44 + i * 2)); be.push(b.readInt16BE(44 + i * 2)); }
console.log('first LE', le.join(' ')); console.log('first BE', be.join(' '));
// smoothness: mean abs diff between neighbours, LE vs BE (real audio is smooth)
let dl = 0, db = 0; for (let i = 1; i < n; i++) { dl += Math.abs(b.readInt16LE(44 + i * 2) - b.readInt16LE(42 + i * 2)); db += Math.abs(b.readInt16BE(44 + i * 2) - b.readInt16BE(42 + i * 2)); }
console.log('mean |diff| LE', (dl / n).toFixed(0), 'BE', (db / n).toFixed(0));
// 50ms windows RMS profile (LE)
const w = 1200, prof = []; for (let s = 0; s + w < n; s += w * 4) { let q = 0; for (let i = s; i < s + w; i++) { const v = b.readInt16LE(44 + i * 2) / 32768; q += v * v; } prof.push((10 * Math.log10(q / w + 1e-12)).toFixed(0)); }
console.log('rms profile dB (every 200ms):', prof.join(' '));
