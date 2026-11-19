// Section label in Geist Mono (styleframe a2 "03 — Generate"), blur-slide entrance/exit.
import React from 'react';
import { E, fseg, lerp } from '../motion';
import { C, MONO, SANS } from '../theme';

export const Kicker: React.FC<{ frame: number; n: string; label: string; line?: string; start?: number; end?: number; dark?: boolean; style?: React.CSSProperties }> = ({ frame, n, label, line, start = 10, end, dark, style }) => {
  const p = fseg(frame, start, start + 20, E.outCubic) * (end === undefined ? 1 : 1 - fseg(frame, end - 14, end, E.inCubic));
  const p2 = fseg(frame, start + 8, start + 28, E.outCubic) * (end === undefined ? 1 : 1 - fseg(frame, end - 14, end, E.inCubic));
  return (
    <div style={{ position: 'absolute', left: 120, bottom: 80, display: 'flex', gap: 22, alignItems: 'baseline', padding: line ? 0 : '10px 18px', borderRadius: 999, background: line || dark ? undefined : 'oklch(1 0 0 / 0.86)', boxShadow: line || dark ? undefined : '0 6px 24px -8px oklch(0.2 0.02 230 / 0.25)', opacity: line ? 1 : p, ...style }}>
      <span style={{ fontFamily: MONO, fontSize: 20, fontWeight: 500, letterSpacing: '0.14em', textTransform: 'uppercase', color: dark ? C.sunset : C.coralDeep,
        opacity: p, transform: `translateY(${lerp(p, 20, 0)}px)`, filter: `blur(${(1 - p) * 8}px)` }}>{n} — {label}</span>
      {line ? (
        <span style={{ fontFamily: SANS, fontSize: 40, fontWeight: 600, letterSpacing: '-0.02em', color: dark ? 'white' : C.ink,
          opacity: p2, transform: `translateY(${lerp(p2, 26, 0)}px)`, filter: `blur(${(1 - p2) * 8}px)` }}>{line}</span>
      ) : null}
    </div>
  );
};
