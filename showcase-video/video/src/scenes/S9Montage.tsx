// Shot 9 · Montage — wall-reveal-moves · bento-light-up (demos/ui-entrance/wall-reveal-moves/BentoLightUp.tsx), light theme:
// the bento waits dimmed (opacity 0.18, +20px); each tile in turn: a coral stroke runs once round it (pathLength 100,
// 8f out-cubic), content lights and rises in relay from +6f (back-out(0.3,1.4,0.5,1), 8f), the stroke anneals to a thin
// edge; even 12f cadence; when all are lit the wall pushes 1→1.04 over 25f, then holds still.
import React from 'react';
import { AbsoluteFill, Easing, interpolate, staticFile, useCurrentFrame } from 'remotion';
import { Kicker } from '../components/Kicker';
import { C, MONO } from '../theme';

export const S9_DURATION = 200; // 180 + room for the narration line to finish (ends ~185)
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;
const FIRST = 16, GAP = 12;

type Tile = { label: string; tex: string; x: number; y: number; w: number; h: number; src: { x: number; y: number; w: number } };
const TILES: Tile[] = [
  { label: 'Brand kit', tex: 'brand-full', x: 240, y: 100, w: 600, h: 360, src: { x: 722, y: 120, w: 624 } },
  { label: 'Sample posts', tex: 'samples-full', x: 880, y: 100, w: 800, h: 360, src: { x: 722, y: 120, w: 974 } },
  { label: 'Media library', tex: 'media-full', x: 240, y: 500, w: 1440, h: 270, src: { x: 480, y: 500, w: 1216 } },
  { label: 'Analytics', tex: 'analytics-full', x: 240, y: 810, w: 1440, h: 150, src: { x: 480, y: 130, w: 1216 } },
];

const TileView: React.FC<{ t: Tile; i: number; f: number }> = ({ t, i, f }) => {
  const start = FIRST + i * GAP;
  const draw = interpolate(f, [start, start + 8], [0, 1], { ...cl, easing: Easing.out(Easing.cubic) });
  const strokeFade = interpolate(f, [start + 12, start + 26], [1, 0.35], { ...cl, easing: Easing.out(Easing.quad) });
  const lit = interpolate(f, [start + 6, start + 14], [0, 1], { ...cl, easing: Easing.out(Easing.cubic) });
  const rise = interpolate(f, [start + 6, start + 14], [0, 1], { ...cl, easing: Easing.bezier(0.3, 1.4, 0.5, 1) });
  const jitter = Math.abs((Math.sin(i * 127.3) * 43758.5453) % 1);
  const glow = lit * (1 - lit) * 4 * (14 + jitter * 6);
  const s = t.w / t.src.w;
  const ty = 20 * (1 - rise);
  return (
    <div style={{ position: 'absolute', left: t.x, top: t.y, width: t.w, height: t.h }}>
      <div style={{ position: 'absolute', inset: 0, borderRadius: 16, overflow: 'hidden', background: 'white', border: `1px solid ${C.border}`,
        opacity: 0.18 + 0.82 * lit, transform: `translateY(${ty}px)`, boxShadow: `0 20px 50px -24px oklch(0.2 0.02 230 / 0.3), 0 0 ${glow}px oklch(0.665 0.18 35 / ${0.35 * lit * (1 - lit) * 4})`,
        backgroundImage: `url(${staticFile(`textures/${t.tex}.png`)})`, backgroundSize: `${1920 * s}px auto`, backgroundPosition: `${-t.src.x * s}px ${-t.src.y * s}px`, backgroundRepeat: 'no-repeat' }}>
        <div style={{ position: 'absolute', right: 14, top: 14, padding: '7px 12px', borderRadius: 999, background: 'oklch(0.2 0.02 230 / 0.82)', color: 'white',
          font: `500 15px ${MONO}`, letterSpacing: '0.12em', textTransform: 'uppercase' }}>{t.label}</div>
      </div>
      {draw > 0 ? (
        <svg width={t.w} height={t.h} viewBox={`0 0 ${t.w} ${t.h}`} style={{ position: 'absolute', left: 0, top: ty, overflow: 'visible' }}>
          <rect x={1} y={1} width={t.w - 2} height={t.h - 2} rx={16} fill="none" stroke={C.coral} strokeWidth={4} pathLength={100} strokeDasharray={100}
            strokeDashoffset={100 * (1 - draw)} opacity={strokeFade} style={{ filter: `drop-shadow(0 0 ${6 + jitter * 4}px oklch(0.665 0.18 35 / 0.6))` }} />
        </svg>
      ) : null}
    </div>
  );
};

export const S9Montage: React.FC = () => {
  const f = useCurrentFrame();
  const allLit = FIRST + (TILES.length - 1) * GAP + 16;
  const push = interpolate(f, [allLit, allLit + 25], [1, 1.04], { ...cl, easing: Easing.bezier(0.33, 0, 0.2, 1) });
  return (
    <AbsoluteFill style={{ background: `radial-gradient(80% 70% at 50% 40%, ${C.canvas}, ${C.canvasDeep})`, overflow: 'hidden' }}>
      <AbsoluteFill style={{ transform: `scale(${push})`, transformOrigin: '50% 48%' }}>
        {TILES.map((t, i) => <TileView key={t.label} t={t} i={i} f={f} />)}
      </AbsoluteFill>
      <Kicker frame={f} n="07" label="On brand, every time" start={8} end={176} style={{ left: 80, bottom: 40 }} />
    </AbsoluteFill>
  );
};
