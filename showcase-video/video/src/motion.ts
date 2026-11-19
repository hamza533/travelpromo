// Timing primitives shared by every scene (same semantics as the shot-card demos' _fixtures/Motion).
import { Easing } from 'remotion';

export const E = {
  linear: (t: number) => t,
  outQuad: (t: number) => t * (2 - t),
  inQuad: (t: number) => t * t,
  inCubic: (t: number) => t * t * t,
  outCubic: (t: number) => 1 - Math.pow(1 - t, 3),
  inOutCubic: (t: number) => (t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2),
  outQuart: (t: number) => 1 - Math.pow(1 - t, 4),
  outExpo: (t: number) => (t === 1 ? 1 : 1 - Math.pow(2, -10 * t)),
  outBack: (t: number, s = 1.70158) => 1 + (s + 1) * Math.pow(t - 1, 3) + s * Math.pow(t - 1, 2),
  brand: Easing.bezier(0.25, 0.46, 0.45, 0.94),
  glide: Easing.bezier(0.33, 0, 0.15, 1),
};

export const lerp = (t: number, a: number, b: number) => a + (b - a) * t;
export const clamp01 = (x: number) => Math.min(1, Math.max(0, x));

/** Frame-based segment: progress of `f` through [f0, f1], eased and clamped. */
export const fseg = (f: number, f0: number, f1: number, ease: (x: number) => number = E.linear) =>
  ease(clamp01((f - f0) / Math.max(1e-6, f1 - f0)));

/** Deterministic pseudo-random in [0,1). */
export const rand = (seed: number) => {
  const x = Math.sin(seed * 127.1 + 311.7) * 43758.5453;
  return x - Math.floor(x);
};
