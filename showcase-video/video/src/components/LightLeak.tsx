// transition-hidden-cut · light-leak-burn (demos/transition/transition-hidden-cut/LightLeakBurn.tsx).
// Three warm blobs sweep top-right → bottom-left; ease-in rise 27f to the peak (the hidden cut), ease-out 43f.
// Used ONCE in the film (card rule: single use). Tinted toward the app's sunset/coral instead of amber.
import React from 'react';
import { AbsoluteFill, Easing, interpolate } from 'remotion';

export const leakIntensity = (frame: number, peak: number) => {
  const rise = interpolate(frame, [peak - 27, peak], [0, 1], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: Easing.in(Easing.quad) });
  const fall = interpolate(frame, [peak, peak + 43], [1, 0], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: Easing.out(Easing.cubic) });
  return frame <= peak ? rise : fall;
};

/** Filter for the page layer: the old/new page gets "burned" (contrast down, brightness up) near the peak. */
export const leakPageFilter = (frame: number, peak: number) => {
  const i = leakIntensity(frame, peak);
  return i > 0 ? `contrast(${1 - i * 0.45}) brightness(${1 + i * 0.35})` : undefined;
};

const COLORS = ['#f8cf8a', '#f0a874', '#e58a62'];

export const LightLeak: React.FC<{ frame: number; peak: number }> = ({ frame, peak }) => {
  const intensity = leakIntensity(frame, peak);
  if (intensity <= 0) return null;
  const sweep = interpolate(frame, [peak - 27, peak + 43], [0, 1], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: Easing.bezier(0.4, 0, 0.3, 1) });
  const cx = interpolate(sweep, [0, 1], [2350, -650]);
  const cy = interpolate(sweep, [0, 1], [-500, 1500]);
  const blobs = [0, 1, 2].map((i) => {
    const j1 = (Math.sin(i * 127.3) * 43758) % 1;
    const j2 = (Math.sin(i * 311.7) * 27183) % 1;
    return { dx: i * 260 - 260 + j1 * 90, dy: i * 200 - 200 + j2 * 70, d: 1500 + i * 450, color: COLORS[i], alpha: [0.95, 0.8, 0.55][i] };
  });
  return (
    <AbsoluteFill style={{ pointerEvents: 'none' }}>
      <AbsoluteFill style={{ background: '#eea06e', opacity: intensity * 0.08, mixBlendMode: 'screen' }} />
      {blobs.map((b, i) => (
        <div key={i} style={{ position: 'absolute', left: cx + b.dx - b.d / 2, top: cy + b.dy - b.d / 2, width: b.d, height: b.d, borderRadius: '50%',
          background: `radial-gradient(circle, ${b.color} 0%, ${b.color}cc 30%, transparent 68%)`, filter: 'blur(90px)', mixBlendMode: 'screen', opacity: b.alpha * intensity }} />
      ))}
      <div style={{ position: 'absolute', left: cx - 550, top: cy - 550, width: 1100, height: 1100, borderRadius: '50%',
        background: 'radial-gradient(circle, #fff3dd 0%, #f8cf8aaa 45%, transparent 70%)', filter: 'blur(80px)', mixBlendMode: 'screen', opacity: intensity * intensity }} />
    </AbsoluteFill>
  );
};
