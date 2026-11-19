// Shot 6 · Footage that follows the itinerary. Styleframe C's dotted coral route line (the film's link motif) draws
// stop to stop with a pen dot; at each stop a pin pops and the REAL carousel slide the app picked for that stop rises in.
// Then bezier-source-converge-merge (demos/ui-entrance/bezier-source-converge-merge): the stops travel along their own
// curves into one Reel (inOutCubic), shrinking slowly then dropping to 0 in the last quarter ("absorbed"); the Reel
// pulses once on receipt (+12%); the route erases from its start (reverse of draw-on); stillness.
import React from 'react';
import { AbsoluteFill, Easing, Img, interpolate, OffthreadVideo, Sequence, staticFile, useCurrentFrame } from 'remotion';
import { Kicker } from '../components/Kicker';
import { E, fseg } from '../motion';
import { C, MONO, POST_SHADOW } from '../theme';

export const S6_DURATION = 300;
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;
const H = 'media/hunza/round-1-';

type P = { x: number; y: number };
const START: P = { x: 90, y: 900 };
const STOPS = [
  { p: { x: 330, y: 700 }, day: 'Day 1', name: 'Baltit Fort', img: `${H}luxury-carousel-2.jpg`, card: { x: 215, y: 340 }, rot: -4, labelAbove: false },
  { p: { x: 640, y: 470 }, day: 'Day 3', name: 'Attabad Lake', img: `${H}adventure-carousel-2.jpg`, card: { x: 615, y: 545 }, rot: 3, labelAbove: true },
  { p: { x: 960, y: 700 }, day: 'Day 4', name: 'Passu Cones', img: `${H}value-carousel-3.jpg`, card: { x: 845, y: 340 }, rot: -3, labelAbove: false },
  { p: { x: 1250, y: 420 }, day: 'Day 4', name: 'Khunjerab Pass', img: `${H}adventure-carousel-3.jpg`, card: { x: 1135, y: 480 }, rot: 4, labelAbove: true },
];
const ARRIVE = [36, 84, 132, 180];
const CARD_W = 230, CARD_H = 288;
const PHONE = { cx: 1630, cy: 530, w: 300, h: 533 };
const CONV0 = 200, CONV1 = 252;

// Route: cubic segments through the stops; sampled once for length / pen position.
const pts: P[] = [START, ...STOPS.map((s) => s.p)];
const segs = pts.slice(1).map((b, i) => {
  const a = pts[i];
  const dx = (b.x - a.x) * 0.5;
  return [a, { x: a.x + dx, y: a.y }, { x: b.x - dx, y: b.y }, b] as const;
});
const bez = (s: readonly [P, P, P, P], t: number): P => {
  const u = 1 - t;
  return {
    x: u * u * u * s[0].x + 3 * u * u * t * s[1].x + 3 * u * t * t * s[2].x + t * t * t * s[3].x,
    y: u * u * u * s[0].y + 3 * u * u * t * s[1].y + 3 * u * t * t * s[2].y + t * t * t * s[3].y,
  };
};
const SAMPLES: { p: P; len: number }[] = [];
const SEG_END: number[] = [];
{
  let len = 0, prev = START;
  segs.forEach((s) => {
    for (let k = 1; k <= 60; k++) { const p = bez(s, k / 60); len += Math.hypot(p.x - prev.x, p.y - prev.y); SAMPLES.push({ p, len }); prev = p; }
    SEG_END.push(len);
  });
}
const TOTAL = SEG_END[SEG_END.length - 1];
const D = 'M ' + `${START.x},${START.y} ` + segs.map((s) => `C ${s[1].x},${s[1].y} ${s[2].x},${s[2].y} ${s[3].x},${s[3].y}`).join(' ');
const pointAt = (len: number) => SAMPLES.find((s) => s.len >= len)?.p ?? SAMPLES[SAMPLES.length - 1].p;

// Drawn length: each segment ends exactly when its stop "arrives".
const drawnAt = (f: number) => {
  let start = 10, from = 0;
  for (let i = 0; i < ARRIVE.length; i++) {
    if (f <= ARRIVE[i]) return from + (SEG_END[i] - from) * fseg(f, start, ARRIVE[i], E.inOutCubic);
    from = SEG_END[i]; start = ARRIVE[i] + 6;
  }
  return TOTAL;
};

export const S6Footage: React.FC = () => {
  const f = useCurrentFrame();
  const drawn = drawnAt(f);
  const erase = fseg(f, CONV1 + 4, CONV1 + 20, E.outQuad);
  const pen = pointAt(drawn);
  const penOn = f > 10 && f < ARRIVE[3] + 8;
  const phoneIn = fseg(f, CONV0 - 16, CONV0 + 4, E.outCubic);
  const pulse = interpolate(f, [CONV1 - 10, CONV1 - 2, CONV1 + 8], [0, 0.12, 0], { ...cl, easing: Easing.out(Easing.quad) });

  return (
    <AbsoluteFill style={{ overflow: 'hidden', background: `radial-gradient(circle at 1px 1px, oklch(0.2 0.02 230 / 0.07) 1.2px, transparent 1.4px) 0 0 / 28px 28px, linear-gradient(180deg, ${C.canvas}, oklch(0.975 0.01 70))` }}>
      <svg width={1920} height={1080} style={{ position: 'absolute', inset: 0, overflow: 'visible' }}>
        <defs>
          <mask id="drawn">
            <path d={D} fill="none" stroke="white" strokeWidth={14} strokeLinecap="round" strokeDasharray={TOTAL} strokeDashoffset={erase > 0 ? -erase * TOTAL : TOTAL - drawn} />
          </mask>
        </defs>
        <path d={D} fill="none" stroke={C.coral} strokeWidth={6} strokeLinecap="round" strokeDasharray="2 18" mask="url(#drawn)" />
      </svg>
      {penOn ? <div style={{ position: 'absolute', left: pen.x - 9, top: pen.y - 9, width: 18, height: 18, borderRadius: 9, background: C.coral, boxShadow: '0 0 0 6px oklch(0.665 0.18 35 / 0.18)' }} /> : null}

      {STOPS.map((s, i) => {
        const pin = interpolate(f, [ARRIVE[i], ARRIVE[i] + 10], [0, 1], { ...cl, easing: Easing.bezier(0.34, 1.56, 0.64, 1) });
        const label = fseg(f, ARRIVE[i] + 4, ARRIVE[i] + 20, E.outCubic);
        const enter = fseg(f, ARRIVE[i] + 6, ARRIVE[i] + 24, E.outCubic);
        const conv = fseg(f, CONV0 + i * 4, CONV1 - 12 + i * 4, E.inOutCubic);
        const pinFade = 1 - fseg(f, CONV0, CONV0 + 20);
        // card along its own bezier into the Reel; size 1→0.34 over the first 75%, then →0 (absorbed)
        const a = { x: s.card.x + CARD_W / 2, y: s.card.y + CARD_H / 2 };
        const curve = [a, { x: a.x + 360, y: a.y }, { x: PHONE.cx - 300, y: PHONE.cy }, { x: PHONE.cx, y: PHONE.cy }] as const;
        const pos = bez(curve, conv);
        const size = conv < 0.75 ? 1 - (conv / 0.75) * 0.66 : 0.34 * (1 - (conv - 0.75) / 0.25);
        return (
          <React.Fragment key={i}>
            <div style={{ position: 'absolute', left: s.p.x - 15, top: s.p.y - 34, width: 30, height: 30, borderRadius: '50% 50% 50% 0', background: i === 3 ? C.teal : C.coral,
              transform: `rotate(-45deg) scale(${pin})`, transformOrigin: '50% 100%', boxShadow: '0 0 0 7px white, 0 8px 20px -4px #0004', opacity: pinFade }} />
            <div style={{ position: 'absolute', left: s.p.x - 20, top: s.labelAbove ? s.p.y - 80 : s.p.y + 20, fontFamily: MONO, fontSize: 17, fontWeight: 500, letterSpacing: '0.12em', textTransform: 'uppercase',
              color: C.ink, whiteSpace: 'nowrap', opacity: label * pinFade, transform: `translateY(${(1 - label) * 12}px)` }}>
              <span style={{ color: C.coralDeep }}>{s.day}</span> · {s.name}
            </div>
            {size > 0.001 && enter > 0 ? (
              <div style={{ position: 'absolute', left: pos.x - CARD_W / 2, top: pos.y - CARD_H / 2, width: CARD_W, height: CARD_H, padding: 8, background: 'white', borderRadius: 6,
                boxShadow: POST_SHADOW, opacity: enter, filter: enter < 1 ? `blur(${(1 - enter) * 8}px)` : undefined,
                transform: `translateY(${(1 - enter) * 60}px) rotate(${s.rot * (1 - conv)}deg) scale(${size})` }}>
                <Img src={staticFile(s.img)} style={{ width: '100%', height: '100%', objectFit: 'cover', borderRadius: 3, display: 'block' }} />
              </div>
            ) : null}
          </React.Fragment>
        );
      })}

      {phoneIn > 0 ? (
        <div style={{ position: 'absolute', left: PHONE.cx - PHONE.w / 2, top: PHONE.cy - PHONE.h / 2, width: PHONE.w, height: PHONE.h, borderRadius: 30, overflow: 'hidden',
          border: '6px solid white', background: '#111', boxShadow: POST_SHADOW, opacity: phoneIn, transform: `translateY(${(1 - phoneIn) * 40}px) scale(${1 + pulse})` }}>
          <Sequence from={CONV0 - 16} layout="none">
            <OffthreadVideo src={staticFile(`${H}adventure.mp4`)} muted startFrom={60} style={{ width: '100%', height: '100%', objectFit: 'cover' }} />
          </Sequence>
        </div>
      ) : null}
      <Kicker frame={f} n="04" label="Footage that follows the trip" start={6} end={296} style={{ left: 80, bottom: 56 }} />
    </AbsoluteFill>
  );
};
