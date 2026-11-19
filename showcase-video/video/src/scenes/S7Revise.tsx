// Shot 7 · Revise — a plain-words request, then before-after-slider-scrub
// (demos/data/before-after-slider-scrub/BeforeAfterSliderScrub.tsx) on the SAME post from round 1 vs round 2:
// rest at 8% → fling to 76% in 12f (out-cubic) → bounce to 70% → hold → slow scrub to 40% (~1/5 speed) → still.
// Both sides are real renders (no fake "ugly" before); the handle stretches with velocity (peak ×1.18).
import React from 'react';
import { AbsoluteFill, Easing, Img, interpolate, staticFile, useCurrentFrame } from 'remotion';
import { Kicker } from '../components/Kicker';
import { E, fseg } from '../motion';
import { C, MONO, POST_SHADOW, SANS, SHADOW } from '../theme';

export const S7_DURATION = 210;
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;
const REQUEST = 'More shots of Attabad Lake, please.';
const POST = { x: 1040, y: 150, w: 560, h: 700 };
const T0 = 94, FLING = 106, BOUNCE = 118, HOLD = 136, SCRUB = 184;

const posAt = (f: number) => {
  if (f < FLING) return interpolate(f, [T0, FLING], [8, 76], { ...cl, easing: Easing.out(Easing.cubic) });
  if (f < BOUNCE) return interpolate(f, [FLING, BOUNCE], [76, 70], { ...cl, easing: Easing.inOut(Easing.cubic) });
  if (f < HOLD) return 70;
  return interpolate(f, [HOLD, SCRUB], [70, 40], { ...cl, easing: Easing.inOut(Easing.quad) });
};

export const S7Revise: React.FC = () => {
  const f = useCurrentFrame();
  const card = fseg(f, 0, 18, E.outCubic);
  const chars = Math.floor(interpolate(f, [18, 58], [0, REQUEST.length], cl));
  const send = interpolate(f, [62, 66, 74], [0, 1, 0], cl);
  const sent = fseg(f, 66, 80, E.outCubic);
  const post = fseg(f, 70, 90, E.outCubic);
  const p = posAt(f);
  const x = (p / 100) * POST.w;
  const v = Math.abs(posAt(f) - posAt(f - 1));
  const squish = 1 + Math.min(v / 8, 1) * 0.18;
  const sliderOn = fseg(f, 84, 94);

  return (
    <AbsoluteFill style={{ background: `radial-gradient(90% 70% at 85% 10%, oklch(0.94 0.04 35 / 0.7), transparent 60%), ${C.canvas}`, fontFamily: SANS, overflow: 'hidden' }}>
      {/* the request */}
      <div style={{ position: 'absolute', left: 230, top: 330, width: 640, padding: 28, borderRadius: 18, background: C.card, border: `1px solid ${C.border}`, boxShadow: SHADOW,
        opacity: card, transform: `translateY(${(1 - card) * 40}px)`, filter: card < 1 ? `blur(${(1 - card) * 8}px)` : undefined }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 12, fontSize: 22, fontWeight: 600, color: C.ink }}>
          <span style={{ width: 36, height: 36, borderRadius: 10, background: 'oklch(0.95 0.03 295)', display: 'grid', placeItems: 'center', color: 'oklch(0.5 0.2 295)', fontSize: 20 }}>↻</span>
          Request revision
        </div>
        <div style={{ marginTop: 18, minHeight: 92, padding: '16px 18px', borderRadius: 12, border: `1px solid ${C.border}`, fontSize: 26, lineHeight: 1.4, color: C.ink }}>
          {REQUEST.slice(0, chars)}
          {f < 66 ? <span style={{ display: 'inline-block', width: 2, height: 28, marginLeft: 2, verticalAlign: 'text-bottom', background: C.coral, opacity: Math.floor(f / 8) % 2 ? 0.2 : 1 }} /> : null}
        </div>
        <div style={{ marginTop: 18, display: 'flex', justifyContent: 'flex-end' }}>
          <span style={{ padding: '10px 20px', borderRadius: 10, background: `linear-gradient(90deg, ${C.coral}, oklch(0.8 0.15 70))`, color: 'white', fontSize: 20, fontWeight: 600,
            transform: `scale(${1 - send * 0.04})`, boxShadow: `0 0 0 ${send * 8}px oklch(0.665 0.18 35 / 0.18)` }}>Send</span>
        </div>
        <div style={{ position: 'absolute', left: 28, bottom: -54, fontFamily: MONO, fontSize: 17, letterSpacing: '0.12em', textTransform: 'uppercase', color: C.tealInk, opacity: sent,
          transform: `translateY(${(1 - sent) * 10}px)` }}>✓ Round 2 ready in minutes</div>
      </div>

      {/* the same post, round 1 vs round 2 */}
      <div style={{ position: 'absolute', left: POST.x, top: POST.y, width: POST.w, height: POST.h, borderRadius: 20, overflow: 'hidden', border: '6px solid white', boxShadow: POST_SHADOW,
        opacity: post, transform: `translateY(${(1 - post) * 50}px)`, filter: post < 1 ? `blur(${(1 - post) * 8}px)` : undefined }}>
        <Img src={staticFile('media/hunza/round-1-value-carousel-1.jpg')} style={{ position: 'absolute', inset: 0, width: '100%', height: '100%', objectFit: 'cover' }} />
        <div style={{ position: 'absolute', inset: 0, clipPath: `inset(0 ${POST.w - x}px 0 0)` }}>
          <Img src={staticFile('media/hunza/round-2-value-carousel-1.jpg')} style={{ position: 'absolute', inset: 0, width: '100%', height: '100%', objectFit: 'cover' }} />
        </div>
        <div style={{ position: 'absolute', left: 18, bottom: 18, padding: '7px 12px', borderRadius: 8, background: 'oklch(1 0 0 / 0.92)', font: `500 15px ${MONO}`, letterSpacing: '0.1em', color: C.tealInk, opacity: sliderOn }}>ROUND 2</div>
        <div style={{ position: 'absolute', right: 18, bottom: 18, padding: '7px 12px', borderRadius: 8, background: 'oklch(0.2 0.02 230 / 0.72)', font: `500 15px ${MONO}`, letterSpacing: '0.1em', color: 'white', opacity: sliderOn }}>ROUND 1</div>
        <div style={{ position: 'absolute', left: x - 3, top: 0, width: 6, height: POST.h, background: 'white', boxShadow: '0 0 14px rgba(0,0,0,0.35)', opacity: sliderOn }} />
        <div style={{ position: 'absolute', left: x - 34, top: POST.h / 2 - 34, width: 68, height: 68, borderRadius: 34, background: 'white', boxShadow: '0 6px 24px rgba(0,0,0,0.3)',
          transform: `scaleX(${squish})`, display: 'flex', alignItems: 'center', justifyContent: 'center', gap: 8, opacity: sliderOn }}>
          <div style={{ borderTop: '9px solid transparent', borderBottom: '9px solid transparent', borderRight: `12px solid ${C.coral}` }} />
          <div style={{ borderTop: '9px solid transparent', borderBottom: '9px solid transparent', borderLeft: `12px solid ${C.coral}` }} />
        </div>
      </div>
      <Kicker frame={f} n="05" label="Revise in plain words" start={6} end={206} style={{ left: 80, bottom: 56 }} />
    </AbsoluteFill>
  );
};
