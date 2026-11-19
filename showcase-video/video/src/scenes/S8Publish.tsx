// Shot 8 · Schedule & publish.
// input-trigger-moves · cursor-performance (demos/interaction/input-trigger-moves/CursorPerformancePunchIn.tsx):
// cursor slides in on a characterful bezier with a wrist-flick overshoot (t→1.05 then back), grabs the Reel from
// "Ready to schedule", drags it onto a day; on drop a ripple (60→380, expand/fade decoupled) and a push-in anchored on the
// drop point (1→1.35, hold, ease back — "goes and comes back"). Then icon-performance-moves · pop-burst-confirm
// (demos/effects/icon-performance-moves/PopBurstConfirm.tsx): a half-screen check charges (×0.6, 3f), releases with
// overshoot, rays + ring fire on the same frame, then the tags pop (back easing).
import React from 'react';
import { AbsoluteFill, Easing, Img, interpolate, staticFile, useCurrentFrame } from 'remotion';
import { Kicker } from '../components/Kicker';
import { E, fseg } from '../motion';
import { C, MONO, SANS } from '../theme';
import layout from '../layout.json';

export const S8_DURATION = 330;
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;
const K = layout.calendar;
const CARD = K.ready[0];
const DAY = K.days['18'];
const GRAB = { x: CARD.x + 60, y: CARD.y + 38 };
const DROP = { x: DAY.x + DAY.w / 2, y: DAY.y + 46 };
const T = { inEnd: 46, grab: 56, dragEnd: 108, drop: 110, push: 122, hold: 142, back: 160, pop: 186 };

type P = { x: number; y: number };
const bez = (a: P, b: P, c: P, d: P, t: number): P => {
  const u = 1 - t;
  return { x: u * u * u * a.x + 3 * u * u * t * b.x + 3 * u * t * t * c.x + t * t * t * d.x, y: u * u * u * a.y + 3 * u * u * t * b.y + 3 * u * t * t * c.y + t * t * t * d.y };
};
const IN = [{ x: 820, y: 1150 }, { x: 1300, y: 1180 }, { x: 1800, y: 560 }, GRAB] as const;
const DRAG = [GRAB, { x: GRAB.x - 300, y: GRAB.y - 120 }, { x: DROP.x + 260, y: DROP.y - 260 }, DROP] as const;

const cursorAt = (f: number): P => {
  if (f < T.grab) {
    const t = f < 34 ? interpolate(f, [8, 34], [0, 1.05], { ...cl, easing: Easing.out(Easing.cubic) }) : interpolate(f, [34, T.inEnd], [1.05, 1], { ...cl, easing: Easing.inOut(Easing.quad) });
    return bez(IN[0], IN[1], IN[2], IN[3], t);
  }
  return bez(DRAG[0], DRAG[1], DRAG[2], DRAG[3], fseg(f, T.grab + 4, T.dragEnd, E.inOutCubic));
};

const FbIcon: React.FC<{ s: number }> = ({ s }) => (
  <div style={{ width: s, height: s, borderRadius: s / 2, background: '#1877F2', color: 'white', display: 'grid', placeItems: 'center', fontFamily: 'Arial, sans-serif', fontWeight: 700, fontSize: s * 0.62, lineHeight: 1 }}>f</div>
);
const IgIcon: React.FC<{ s: number }> = ({ s }) => (
  <div style={{ width: s, height: s, borderRadius: s * 0.28, background: 'radial-gradient(circle at 30% 107%, #fdf497 0%, #fd5949 45%, #d6249f 60%, #285AEB 90%)', display: 'grid', placeItems: 'center' }}>
    <div style={{ width: s * 0.56, height: s * 0.56, borderRadius: s * 0.17, border: `${s * 0.07}px solid white`, display: 'grid', placeItems: 'center' }}>
      <div style={{ width: s * 0.2, height: s * 0.2, borderRadius: '50%', border: `${s * 0.07}px solid white` }} />
    </div>
  </div>
);

export const S8Publish: React.FC = () => {
  const f = useCurrentFrame();
  const cur = cursorAt(f);
  const dip = interpolate(f, [T.drop, T.drop + 2, T.drop + 6], [0, 3, 0], cl);
  const zoom = f < T.hold ? interpolate(f, [T.drop, T.push], [1, 1.35], { ...cl, easing: Easing.out(Easing.cubic) }) : interpolate(f, [T.hold, T.back], [1.35, 1], { ...cl, easing: Easing.inOut(Easing.cubic) });
  const pageIn = fseg(f, 0, 18, E.outCubic);
  const hover = fseg(f, T.inEnd, T.inEnd + 4);
  const held = f >= T.grab && f < T.drop;
  const liftP = fseg(f, T.grab, T.grab + 8, E.outCubic);
  const dropP = fseg(f, T.drop, T.drop + 8, E.outCubic);
  const ripple = f >= T.drop && f < T.drop + 26;
  const rD = interpolate(f, [T.drop, T.drop + 22], [60, 380], { ...cl, easing: Easing.out(Easing.cubic) });
  const rO = interpolate(f, [T.drop, T.drop + 26], [0.9, 0], cl);
  const cursorO = f < T.back ? fseg(f, 8, 14) : 1 - fseg(f, T.back, T.back + 10);

  // confirm overlay
  const dim = fseg(f, T.pop - 18, T.pop - 4, E.outCubic);
  const POP = T.pop + 7;
  const scale = f < T.pop - 6 ? 0 : f <= T.pop ? interpolate(f, [T.pop - 6, T.pop], [0, 1], { ...cl, easing: Easing.out(Easing.cubic) })
    : f <= T.pop + 3 ? interpolate(f, [T.pop, T.pop + 3], [1, 0.6], { ...cl, easing: Easing.in(Easing.quad) }) : f <= POP ? 0.6
      : f <= POP + 6 ? interpolate(f, [POP, POP + 6], [0.6, 1.35], { ...cl, easing: Easing.out(Easing.cubic) })
        : interpolate(f, [POP + 6, POP + 17], [1.35, 1], { ...cl, easing: Easing.out(Easing.back(2)) });
  const checkT = interpolate(f, [POP, POP + 8], [0, 1], { ...cl, easing: Easing.out(Easing.cubic) });
  const pt = interpolate(f, [POP, POP + 14], [0, 1], cl);
  const rt = interpolate(f, [POP, POP + 20], [0, 1], cl);
  const tag1 = interpolate(f, [POP + 13, POP + 23], [0, 1], { ...cl, easing: Easing.out(Easing.back(2.6)) });
  const tag2 = interpolate(f, [POP + 24, POP + 34], [0, 1], { ...cl, easing: Easing.out(Easing.back(2.6)) });
  const CX = 960, CY = 430;

  return (
    <AbsoluteFill style={{ background: C.canvas, overflow: 'hidden', fontFamily: SANS }}>
      <AbsoluteFill style={{ opacity: pageIn, filter: dim > 0 ? `blur(${dim * 6}px)` : undefined }}>
        <div style={{ position: 'absolute', inset: 0, transform: `scale(${zoom})`, transformOrigin: `${DROP.x}px ${DROP.y}px` }}>
          <Img src={staticFile('textures/calendar-full.png')} style={{ position: 'absolute', width: 1920, height: K.pageH }} />
          {/* vacated slot once the card is picked up */}
          {f >= T.grab ? <div style={{ position: 'absolute', left: CARD.x, top: CARD.y, width: CARD.w, height: CARD.h, borderRadius: 12, background: C.canvas,
            border: `1.5px dashed ${C.border}`, opacity: liftP }} /> : null}
          {/* hovered card brightens before the grab */}
          {f < T.grab ? <div style={{ position: 'absolute', left: CARD.x, top: CARD.y, width: CARD.w, height: CARD.h, borderRadius: 12, boxShadow: `0 0 0 ${2 * hover}px ${C.teal500}` }} /> : null}
          {/* dragged card follows the cursor, lifted */}
          {held ? (
            <Img src={staticFile('textures/cal-ready-1.png')} style={{ position: 'absolute', left: cur.x - 60, top: cur.y - 38, width: CARD.w, height: CARD.h, borderRadius: 12,
              transform: `rotate(${-3 * liftP}deg) scale(${1 + 0.06 * liftP})`, boxShadow: `0 ${24 * liftP}px ${50 * liftP}px -10px oklch(0.2 0.02 230 / 0.35)` }} />
          ) : null}
          {/* dropped: becomes a scheduled entry in the day cell */}
          {f >= T.drop ? (
            <div style={{ position: 'absolute', left: DAY.x + 6, top: DAY.y + 34, width: DAY.w - 12, height: 22, borderRadius: 7, border: '1.5px solid oklch(0.62 0.2 295)',
              background: 'oklch(0.97 0.02 295)', color: 'oklch(0.45 0.2 295)', font: `600 11px/19px ${SANS}`, padding: '0 6px', whiteSpace: 'nowrap', overflow: 'hidden',
              opacity: dropP, transform: `scale(${1.3 - 0.3 * dropP})`, transformOrigin: 'left center' }}>
              ▶ 9:00 AM <span style={{ fontWeight: 500 }}>Conquer the highest…</span>
            </div>
          ) : null}
          {ripple ? <div style={{ position: 'absolute', left: DROP.x - rD / 2, top: DROP.y - rD / 2, width: rD, height: rD, borderRadius: '50%', border: `${interpolate(f, [T.drop, T.drop + 22], [9, 3], cl)}px solid ${C.coral}`, opacity: rO }} /> : null}
          <svg viewBox="0 0 28 28" width={46} height={46} style={{ position: 'absolute', left: cur.x - 3.4, top: cur.y - 1.7 + dip, opacity: cursorO, filter: 'drop-shadow(0 4px 7px rgba(0,0,0,0.35))' }}>
            <path d="M2 1 L2 23 L8 17.5 L11.5 25 L15.5 23.2 L12 15.8 L20 15 Z" fill="#fff" stroke="#1a2228" strokeWidth={1.6} strokeLinejoin="round" />
          </svg>
        </div>
      </AbsoluteFill>

      {dim > 0 ? <AbsoluteFill style={{ background: 'oklch(0.985 0.004 180 / 0.72)', opacity: dim }} /> : null}
      {scale > 0 ? (
        <>
          {pt > 0 && pt < 1 ? (
            <svg width={1920} height={1080} style={{ position: 'absolute', inset: 0 }}>
              {Array.from({ length: 10 }, (_, i) => {
                const a = (i / 10) * Math.PI * 2 + 0.2;
                const d = 150 + 130 * Easing.out(Easing.cubic)(pt), len = 34 * (1 - pt);
                return <line key={i} x1={CX + Math.cos(a) * d} y1={CY + Math.sin(a) * d} x2={CX + Math.cos(a) * (d + len)} y2={CY + Math.sin(a) * (d + len)}
                  stroke={i % 5 < 2 ? C.coral : C.teal} strokeWidth={10} strokeLinecap="round" opacity={1 - pt} />;
              })}
            </svg>
          ) : null}
          {rt > 0 && rt < 1 ? <div style={{ position: 'absolute', left: CX - (140 + 210 * Easing.out(Easing.cubic)(rt)), top: CY - (140 + 210 * Easing.out(Easing.cubic)(rt)),
            width: 2 * (140 + 210 * Easing.out(Easing.cubic)(rt)), height: 2 * (140 + 210 * Easing.out(Easing.cubic)(rt)), borderRadius: '50%', border: `${12 - 9 * rt}px solid ${C.teal500}`, opacity: 0.85 * (1 - rt) }} /> : null}
          <svg width={320} height={320} viewBox="0 0 480 480" style={{ position: 'absolute', left: CX - 160, top: CY - 160, transform: `scale(${scale})` }}>
            <circle cx={240} cy={240} r={190} fill="white" stroke={C.teal} strokeWidth={22} />
            {checkT > 0 ? <path d="M 150 245 L 215 310 L 340 175" fill="none" stroke={C.coral} strokeWidth={34} strokeLinecap="round" strokeLinejoin="round" pathLength={1} strokeDasharray={1} strokeDashoffset={1 - checkT} /> : null}
          </svg>
          <div style={{ position: 'absolute', left: 0, right: 0, top: CY + 200, display: 'flex', justifyContent: 'center' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 16, padding: '14px 26px', borderRadius: 999, background: 'white', boxShadow: '0 20px 50px -18px oklch(0.2 0.02 230 / 0.35), 0 0 0 1px oklch(0.91 0.01 210)',
              fontSize: 30, fontWeight: 600, color: C.ink, opacity: Math.min(1, tag1 * 1.4), transform: `scale(${tag1})` }}>
              <FbIcon s={36} /><IgIcon s={36} /> Published on time · Thu 18, 9:00 AM
            </div>
          </div>
          <div style={{ position: 'absolute', left: 0, right: 0, top: CY + 288, display: 'flex', justifyContent: 'center' }}>
            <div style={{ padding: '9px 18px', borderRadius: 999, background: C.tealSoft, color: C.tealInk, font: `500 18px ${MONO}`, letterSpacing: '0.1em', textTransform: 'uppercase',
              opacity: Math.min(1, tag2 * 1.4), transform: `scale(${tag2})` }}>+ Meta ad ready · paused until you say go</div>
          </div>
        </>
      ) : null}
      <Kicker frame={f} n="06" label="Schedule & publish" start={6} end={T.pop - 10} style={{ left: 80, bottom: 56 }} />
    </AbsoluteFill>
  );
};
