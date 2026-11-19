// Shot 10 · Outro — outro-group-photo-launch (demos/outro/outro-group-photo-launch/OutroGroupPhotoLaunch.tsx):
// one representative element of every feature flies in from all sides (cue every 3f, 12f flight, bezier y1>1 overshoot,
// ghost trail, landing glow), the crane drops (rotateX 4°→0, scale 1.06→1) then pushes slowly; the wordmark sets letter
// by letter while everything "steps back" (−12% opacity, −8% saturation); rule grows with extension lines; stage light,
// opening light sweep and deterministic warm dust. Sign-off holds ≥1 s. No caption (clean outro).
import React from 'react';
import { AbsoluteFill, Easing, Img, interpolate, staticFile, useCurrentFrame } from 'remotion';
import { LogoMark } from '../components/Brand';
import { C, MONO, SANS } from '../theme';
import { OUTRO_ELEMENTS } from '../assets';

export const S10_DURATION = 200;
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;
const FLY_EASE = Easing.bezier(0.34, 1.4, 0.44, 1);
const CRANE_EASE = Easing.bezier(0.3, 0, 0.2, 1);
const LETTERS = 'TravelPromo'.split('');
const WM = 132;

const DUST = Array.from({ length: 20 }, (_, i) => ({
  x: (i * 439 + 137) % 1920, y0: (i * 613 + 271) % 1080, rise: 0.3 + (i % 5) * 0.11, swayAmp: 9 + (i % 4) * 5,
  swayFreq: 0.022 + (i % 3) * 0.008, phase: (i * 0.83) % (Math.PI * 2), size: 2 + (i % 3) * 0.6, opacity: 0.18 + ((i * 7) % 5) * 0.05,
}));

export const S10Outro: React.FC = () => {
  const f = useCurrentFrame();
  const D = S10_DURATION;
  const recede = interpolate(f, [42, 50], [0, 1], cl);
  const craneT = interpolate(f, [0, 40], [0, 1], { ...cl, easing: CRANE_EASE });
  const pushT = interpolate(f, [40, D], [0, 1], cl);
  const camScale = 1.06 - 0.06 * craneT + 0.035 * pushT;
  const camTilt = 4 * (1 - craneT);
  const sweepX = interpolate(f, [2, 14], [-700, 2020], { ...cl, easing: Easing.bezier(0.4, 0, 0.6, 1) });
  const sweepO = interpolate(f, [2, 5, 11, 14], [0, 0.14, 0.14, 0], cl);
  const stage = interpolate(f, [42, 50, 58], [0, 0.55, 0.3], cl);
  const rule = interpolate(f, [62, 74], [0, 1], { ...cl, easing: Easing.bezier(0.3, 0, 0.2, 1) });
  const ruleExt = interpolate(f, [62, 70], [0, 1], { ...cl, easing: Easing.bezier(0.3, 0, 0.2, 1) });
  const ruleExtFade = interpolate(f, [70, 76], [1, 0], cl);
  const tag = interpolate(f, [72, 90], [0, 1], { ...cl, easing: Easing.out(Easing.cubic) });
  const mark = interpolate(f, [40, 50], [0, 1], { ...cl, easing: Easing.bezier(0.2, 0.75, 0.3, 1) });
  const spacing = interpolate(f, [66, 70], [-0.03, -0.018], { ...cl, easing: Easing.bezier(0.3, 0, 0.2, 1) });

  return (
    <AbsoluteFill style={{ background: C.canvas, overflow: 'hidden', fontFamily: SANS }}>
      <AbsoluteFill style={{ background: `radial-gradient(90% 80% at 50% 110%, oklch(0.88 0.08 40 / 0.6), transparent 60%)` }} />
      <AbsoluteFill style={{ transform: `perspective(1400px) rotateX(${camTilt}deg) scale(${camScale})`, transformOrigin: '50% 45%' }}>
        {OUTRO_ELEMENTS.map((el) => {
          if (f < el.cue) return null;
          const t = interpolate(f, [el.cue, el.cue + 12], [0, 1], { ...cl, easing: FLY_EASE });
          const lin = interpolate(f, [el.cue, el.cue + 12], [0, 1], cl);
          const o = interpolate(f, [el.cue, el.cue + 3], [0, 1], cl) * (1 - 0.12 * recede);
          const x = el.dx * (1 - t), y = el.dy * (1 - t);
          const rot = el.rot * (2 - t);
          const s = 1.12 - 0.12 * t;
          const air = Math.max(0, 1 - t);
          const glow = f >= el.cue + 12 && f < el.cue + 18 ? interpolate(f, [el.cue + 12, el.cue + 18], [0.35, 0], cl) : 0;
          const common: React.CSSProperties = { position: 'absolute', left: el.cx - el.w / 2, top: el.cy - el.h / 2, width: el.w, height: el.h, borderRadius: el.radius, overflow: 'hidden', transformOrigin: 'center' };
          return (
            <React.Fragment key={el.key}>
              {lin > 0.05 && lin < 0.95 ? (
                <div style={{ ...common, transform: `translate(${x + el.dx * 0.08}px, ${y + el.dy * 0.08}px) rotate(${rot}deg) scale(${s})`, opacity: 0.2 * (1 - lin), filter: 'blur(8px)' }}>
                  <Img src={staticFile(el.src)} style={{ width: '100%', height: '100%', objectFit: 'cover' }} />
                </div>
              ) : null}
              <div style={{ ...common, transform: `translate(${x}px, ${y}px) rotate(${rot}deg) scale(${s})`, opacity: o, filter: `saturate(${1 - 0.08 * recede})`,
                border: el.border ? `${el.border}px solid white` : '1px solid oklch(0.91 0.01 210)', background: 'white',
                boxShadow: `0 ${10 + 26 * air}px ${24 + 46 * air}px oklch(0.2 0.02 230 / ${0.16 + 0.1 * air}), 0 2px 6px oklch(0.2 0.02 230 / 0.08)` }}>
                <Img src={staticFile(el.src)} style={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }} />
              </div>
              {glow > 0 ? (
                <div style={{ position: 'absolute', left: el.cx - el.w * 0.6, top: el.cy - el.w * 0.6, width: el.w * 1.2, height: el.w * 1.2, borderRadius: '50%',
                  background: 'radial-gradient(circle, oklch(0.8 0.14 45 / 0.9), oklch(0.8 0.14 45 / 0) 70%)', opacity: glow, mixBlendMode: 'multiply' }} />
              ) : null}
            </React.Fragment>
          );
        })}
        {/* soft scrim so the wordmark reads over the group photo */}
        <AbsoluteFill style={{ background: `radial-gradient(820px 380px at 50% 47%, oklch(0.985 0.004 180 / ${0.92 * recede}), oklch(0.985 0.004 180 / 0) 75%)` }} />
      </AbsoluteFill>

      <AbsoluteFill style={{ pointerEvents: 'none' }}>
        {DUST.map((d, i) => {
          const y = (((d.y0 - f * d.rise) % 1080) + 1080) % 1080;
          const x = d.x + Math.sin(f * d.swayFreq + d.phase) * d.swayAmp;
          return <div key={i} style={{ position: 'absolute', left: x, top: y, width: d.size, height: d.size, borderRadius: '50%', background: C.coral, opacity: d.opacity }} />;
        })}
      </AbsoluteFill>
      {sweepO > 0 ? (
        <AbsoluteFill style={{ mixBlendMode: 'overlay' }}>
          <div style={{ position: 'absolute', top: 0, bottom: 0, left: sweepX - 300, width: 600, background: 'linear-gradient(90deg, rgba(255,240,225,0), rgba(255,240,225,1) 50%, rgba(255,240,225,0))', opacity: sweepO }} />
        </AbsoluteFill>
      ) : null}
      {stage > 0 ? <AbsoluteFill style={{ background: 'radial-gradient(760px 380px at 960px 480px, rgba(255,247,238,0.95), rgba(255,247,238,0.35) 55%, rgba(255,247,238,0) 75%)', opacity: stage }} /> : null}

      <AbsoluteFill style={{ justifyContent: 'center', alignItems: 'center' }}>
        <div style={{ textAlign: 'center', transform: 'translateY(-20px)' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 34, justifyContent: 'center' }}>
            <LogoMark size={WM * 0.95} style={{ opacity: mark, transform: `scale(${1.3 - 0.3 * mark})`, filter: `blur(${(1 - mark) * 8}px)` }} />
            <div style={{ display: 'flex', fontSize: WM, fontWeight: 650, letterSpacing: `${spacing}em`, lineHeight: 1 }}>
              {LETTERS.map((ch, i) => {
                const delay = Math.round(44 + i * 1.8);
                const t = interpolate(f, [delay, delay + 8], [0, 1], { ...cl, easing: Easing.bezier(0.2, 0.75, 0.3, 1) });
                return <span key={i} style={{ display: 'inline-block', color: i >= 6 ? C.coral : C.ink, opacity: t, transform: `translateY(${(1 - t) * 28}px) scale(${1.35 - 0.35 * t})`, filter: `blur(${(1 - t) * 8}px)` }}>{ch}</span>;
              })}
            </div>
          </div>
          <div style={{ position: 'relative', height: 6, width: 280, margin: '34px auto 0' }}>
            <div style={{ position: 'absolute', inset: 0, borderRadius: 3, background: C.coral, transform: `scaleX(${rule})` }} />
            {ruleExt > 0 && ruleExtFade > 0 ? (
              <>
                <div style={{ position: 'absolute', top: 2.5, height: 1, right: '100%', width: 190 * ruleExt, background: C.coral, opacity: ruleExtFade }} />
                <div style={{ position: 'absolute', top: 2.5, height: 1, left: '100%', width: 190 * ruleExt, background: C.coral, opacity: ruleExtFade }} />
              </>
            ) : null}
          </div>
          <div style={{ marginTop: 30, fontSize: 46, color: C.muted, letterSpacing: '-0.01em', opacity: tag, transform: `translateY(${(1 - tag) * 16}px)` }}>
            <span style={{ color: C.ink, fontWeight: 600 }}>Your tours.</span> Ready to post.
          </div>
          <div style={{ marginTop: 22, fontFamily: MONO, fontSize: 18, letterSpacing: '0.16em', textTransform: 'uppercase', color: C.tealInk, opacity: tag * 0.9 }}>
            AI content studio for tour agencies
          </div>
        </div>
      </AbsoluteFill>
    </AbsoluteFill>
  );
};
