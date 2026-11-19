// A rendered post (9:16 or 4:5) as a floating card, with the contact-shadow-lift body move
// (references/shots/ui-entrance/element-body-moves.md · B, demos/.../ContactShadowLift.tsx):
// lift 10f out-cubic to −28px / ×1.08 while an independent ellipse shadow grows 1→1.72 and fades 0.55→0.18;
// hover 18f; drop 8f in-cubic; 2f squash at 0.99; 5f settle. Card itself has no box-shadow while lifting.
import React from 'react';
import { Img, interpolate, Easing, staticFile } from 'remotion';
import { POST_SHADOW } from '../theme';

const outCubic = Easing.out(Easing.cubic);
const inCubic = Easing.in(Easing.cubic);
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;
const LIFT_Y = -28;
const LIFT_S = 1.08;

export const liftMotion = (t: number) => {
  const y = interpolate(t, [0, 10], [0, LIFT_Y], { ...cl, easing: outCubic }) + interpolate(t, [28, 36], [0, -LIFT_Y], { ...cl, easing: inCubic });
  const s = t < 28 ? interpolate(t, [0, 10], [1, LIFT_S], { ...cl, easing: outCubic })
    : t < 38 ? interpolate(t, [28, 36], [LIFT_S, 0.99], { ...cl, easing: inCubic })
      : interpolate(t, [38, 43], [0.99, 1], { ...cl, easing: outCubic });
  const lift = interpolate(t, [0, 10], [0, 1], { ...cl, easing: outCubic }) - interpolate(t, [28, 36], [0, 1], { ...cl, easing: inCubic });
  return { y, s, lift };
};

export const PostCard: React.FC<{
  src: string;
  x: number; y: number; w: number; h: number;
  rotate?: number;
  enter?: number; // 0..1 entrance progress (rise + fade + blur, blur-slide channels)
  liftT?: number; // local frame of the lift move (undefined = none)
  radius?: number;
  border?: number;
  style?: React.CSSProperties;
}> = ({ src, x, y, w, h, rotate = 0, enter = 1, liftT, radius = 26, border = 6, style }) => {
  const m = liftT === undefined ? { y: 0, s: 1, lift: 0 } : liftMotion(liftT);
  const lifting = m.lift > 0.001;
  const rise = (1 - enter) * 70;
  return (
    <div style={{ position: 'absolute', left: x, top: y, width: w, height: h, opacity: enter, filter: enter < 1 ? `blur(${(1 - enter) * 10}px)` : undefined, transform: `translateY(${rise}px) rotate(${rotate}deg)`, ...style }}>
      {/* independent contact shadow (stays "on the table") */}
      <div style={{ position: 'absolute', left: w * 0.06, top: h - 24, width: w * 0.88, height: 48, borderRadius: '50%',
        background: 'radial-gradient(ellipse at center, rgba(10,20,30,0.9) 0%, rgba(10,20,30,0.45) 42%, rgba(0,0,0,0) 72%)',
        transform: `scale(${1 + 0.72 * m.lift})`, opacity: lifting ? 0.55 - 0.37 * m.lift : 0 }} />
      <div style={{ position: 'absolute', inset: 0, borderRadius: radius, overflow: 'hidden', border: `${border}px solid white`, background: 'white',
        boxShadow: lifting ? 'none' : POST_SHADOW, transform: `translateY(${m.y}px) scale(${m.s})` }}>
        <Img src={staticFile(src)} style={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }} />
      </div>
    </div>
  );
};
