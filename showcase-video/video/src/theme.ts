// Design tokens lifted from frontend/src/app/globals.css (light theme). See ../design-spec.md §3.
import { loadFont as loadGeist } from '@remotion/google-fonts/Geist';
import { loadFont as loadGeistMono } from '@remotion/google-fonts/GeistMono';

export const { fontFamily: SANS } = loadGeist('normal', { weights: ['400', '500', '600', '700'], subsets: ['latin'] });
export const { fontFamily: MONO } = loadGeistMono('normal', { weights: ['400', '500'], subsets: ['latin'] });

export const C = {
  canvas: 'oklch(0.985 0.004 180)',
  canvasDeep: 'oklch(0.965 0.012 190)',
  ink: 'oklch(0.2 0.02 230)',
  muted: 'oklch(0.5 0.02 230)',
  card: '#ffffff',
  border: 'oklch(0.91 0.01 210)',
  teal: 'oklch(0.56 0.11 185)',
  teal500: 'oklch(0.704 0.14 182.5)',
  tealSoft: 'oklch(0.955 0.02 185)',
  tealInk: 'oklch(0.36 0.07 190)',
  coral: 'oklch(0.665 0.18 35)',
  coralSoft: 'oklch(0.94 0.04 35)',
  coralDeep: 'oklch(0.585 0.18 33)',
  sunset: 'oklch(0.82 0.12 45)',
  glow: 'oklch(0.8 0.14 45 / 0.45)',
};

export const SHADOW = '0 2px 6px oklch(0.2 0.02 230 / 0.06), 0 30px 80px -20px oklch(0.2 0.02 230 / 0.28)';
export const POST_SHADOW = '0 30px 70px -18px oklch(0.15 0.03 230 / 0.55)';
export const RADIUS = 12;

// Motion tokens: "friendly/approachable", calmed for narration.
export const EASE_IN = [0.25, 0.46, 0.45, 0.94] as const;
