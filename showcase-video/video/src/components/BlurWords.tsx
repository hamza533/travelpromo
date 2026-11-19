// blur-slide (references/shots/typography/blur-slide.md, demos/typography/blur-slide/BlurSlide.tsx):
// words enter with y, blur and opacity on ONE shared outCubic progress; ~3.5f word stagger, ~20f per word.
import React from 'react';
import { E, fseg, lerp } from '../motion';

export type Word = { text: string; color?: string };

export const BlurWords: React.FC<{
  words: (string | Word)[];
  frame: number; // local frame
  start: number; // first word starts here
  gap?: number; // frames between words (card: ~3.5f title, ~2.5f subtitle)
  dur?: number; // frames per word (card: ~20f)
  dy?: number; // card: 40px title, 26px subtitle (design 480-wide → scaled ×4 here)
  blur?: number; // card: 10 (scaled with stage)
  style?: React.CSSProperties;
  out?: { start: number; dur: number }; // optional exit: same channels reversed
}> = ({ words, frame, start, gap = 3.5, dur = 20, dy = 40, blur = 10, style, out }) => {
  const exit = out ? fseg(frame, out.start, out.start + out.dur, E.inCubic) : 0;
  return (
    <div style={{ display: 'flex', flexWrap: 'wrap', columnGap: '0.28em', ...style }}>
      {words.map((w, i) => {
        const word = typeof w === 'string' ? { text: w } : w;
        const p = fseg(frame, start + i * gap, start + i * gap + dur, E.outCubic) * (1 - exit);
        return (
          <span key={i} style={{ display: 'inline-block', color: word.color, opacity: p, transform: `translateY(${lerp(p, dy, 0)}px)`, filter: `blur(${(1 - p) * blur}px)` }}>
            {word.text}
          </span>
        );
      })}
    </div>
  );
};
