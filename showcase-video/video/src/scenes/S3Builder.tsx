// Shot 3 · Campaign builder — cursor-flyover (demos/camera/cursor-flyover/CursorFlyover.tsx):
// one camera + cursor table, same inOutCubic interpolation (they are one system); the page fades in from blur 5px;
// four stops (formats → footage → music → Generate), equal "visiting steps": 30f move + ≥30f hold, click ripple on arrival.
import React from 'react';
import { AbsoluteFill, Img, staticFile, useCurrentFrame } from 'remotion';
import { Cursor } from '../components/Cursor';
import { Kicker } from '../components/Kicker';
import { E, fseg } from '../motion';
import layout from '../layout.json';

export const S3_DURATION = 300;
const B = layout.builder;
const center = (b: { x: number; y: number; w: number; h: number }) => ({ x: b.x + b.w / 2, y: b.y + b.h / 2 });

type Stop = { cx: number; cy: number; z: number; px: number; py: number };
const carousel = center(B.formats.carousel);
const blend = center(B.footage.blend);
const music = center(B.music.auto);
const gen = center(B.generate);
const STOPS: Stop[] = [
  { cx: 1080, cy: 560, z: 1.0, px: 1240, py: 640 },
  { cx: 1320, cy: 345, z: 1.6, px: carousel.x, py: carousel.y },
  { cx: 860, cy: 345, z: 1.6, px: blend.x + 40, py: blend.y },
  { cx: 860, cy: 860, z: 1.6, px: music.x + 40, py: music.y },
  { cx: 1180, cy: 700, z: 1.42, px: gen.x, py: gen.y },
];
const WIN: [number, number][] = [[40, 72], [102, 134], [164, 196], [226, 258]];
const KEYS = ['cx', 'cy', 'z', 'px', 'py'] as const;

const cam = (f: number) => {
  const v = { ...STOPS[0] };
  let prev = STOPS[0];
  WIN.forEach(([a, b], i) => {
    const u = fseg(f, a, b, E.inOutCubic);
    for (const k of KEYS) v[k] += u * (STOPS[i + 1][k] - prev[k]);
    prev = STOPS[i + 1];
  });
  return v;
};

export const S3Builder: React.FC = () => {
  const f = useCurrentFrame();
  const v = cam(f);
  const fade = fseg(f, 0, 24, E.outCubic);
  const breathe = Math.sin(f / 22) * 0.4; // ≤1px idle drift during holds (card tip)
  let click = -1;
  WIN.forEach(([, b]) => { if (f >= b && f < b + 16) click = (f - b) / 16; });
  const sx = 960 + (v.px - v.cx) * v.z;
  const sy = 540 + (v.py - v.cy) * v.z;
  return (
    <AbsoluteFill style={{ background: 'oklch(0.985 0.004 180)', overflow: 'hidden' }}>
      <div style={{ position: 'absolute', width: 1920, height: B.pageH, transformOrigin: '0 0', opacity: fade, filter: fade < 1 ? `blur(${(1 - fade) * 5}px)` : undefined,
        transform: `translate(${960 - v.cx * v.z}px, ${540 - v.cy * v.z + breathe}px) scale(${v.z})` }}>
        <Img src={staticFile('textures/builder-review.png')} style={{ width: 1920, height: B.pageH }} />
      </div>
      <Cursor x={sx} y={sy + breathe} click={click} opacity={fseg(f, 20, 34)} />
      <Kicker frame={f} n="02" label="Choose" start={16} end={296} style={{ left: 80, bottom: 56 }} />
    </AbsoluteFill>
  );
};
