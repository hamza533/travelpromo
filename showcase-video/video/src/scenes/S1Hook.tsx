// Shot 1 · Hook (styleframe a1). Valley photo slow push-in under a warm glow; headline via blur-slide;
// two real posts rise in, then one is "called out" with contact-shadow-lift.
import React from 'react';
import { AbsoluteFill, Img, staticFile, useCurrentFrame } from 'remotion';
import { BlurWords } from '../components/BlurWords';
import { LogoMark, Wordmark } from '../components/Brand';
import { PostCard } from '../components/PostCard';
import { E, fseg, lerp } from '../motion';
import { C, SANS } from '../theme';
import { ASSETS } from '../assets';

export const S1_DURATION = 210;

export const S1Hook: React.FC = () => {
  const f = useCurrentFrame();
  const push = fseg(f, 0, 260, E.glide);
  const chip = fseg(f, 4, 26, E.outCubic);
  return (
    <AbsoluteFill style={{ background: '#1b2a2c', overflow: 'hidden', fontFamily: SANS }}>
      <Img src={staticFile(ASSETS.heroPhoto)} style={{ position: 'absolute', inset: 0, width: '100%', height: '100%', objectFit: 'cover', objectPosition: 'center 62%',
        transform: `scale(${lerp(push, 1.02, 1.09)}) translateX(${lerp(push, 0, -24)}px)` }} />
      <AbsoluteFill style={{ background: `radial-gradient(120% 90% at 100% 0%, oklch(0.75 0.15 45 / 0.38), transparent 55%), linear-gradient(90deg, oklch(0.18 0.03 230 / 0.8) 0%, oklch(0.18 0.03 230 / 0.38) 50%, transparent 76%)` }} />

      <div style={{ position: 'absolute', left: 140, top: 120, display: 'flex', gap: 14, alignItems: 'center', padding: '12px 24px 12px 12px', borderRadius: 999,
        background: 'oklch(1 0 0 / 0.16)', border: '1px solid oklch(1 0 0 / 0.3)', backdropFilter: 'blur(14px)',
        opacity: chip, transform: `translateY(${lerp(chip, 26, 0)}px)`, filter: `blur(${(1 - chip) * 10}px)` }}>
        <LogoMark size={44} />
        <Wordmark size={30} color="white" />
      </div>

      <BlurWords frame={f} start={12} gap={3.5} dur={20} dy={40}
        words={['Turn', 'every', 'tour', 'into', { text: 'scroll‑stopping', color: C.sunset }, 'posts.']}
        style={{ position: 'absolute', left: 140, top: 290, width: 1000, color: 'white', fontSize: 96, lineHeight: 1.04, fontWeight: 650, letterSpacing: '-0.035em' }} />
      <BlurWords frame={f} start={40} gap={2.5} dur={20} dy={26}
        words={'Reels, carousels and stories, written, cut and branded from your itinerary.'.split(' ')}
        style={{ position: 'absolute', left: 144, top: 520, width: 780, color: 'oklch(0.95 0.01 210 / 0.9)', fontSize: 30, lineHeight: 1.4, fontWeight: 400 }} />

      <PostCard src={ASSETS.posts.reelA} x={1180} y={250} w={300} h={533} rotate={-6} enter={fseg(f, 52, 76, E.outCubic)} />
      <PostCard src={ASSETS.posts.storyA} x={1440} y={190} w={300} h={533} rotate={4} enter={fseg(f, 64, 88, E.outCubic)} liftT={f - 118} />
    </AbsoluteFill>
  );
};
