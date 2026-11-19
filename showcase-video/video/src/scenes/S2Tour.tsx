// Shot 2 · Add a tour — document-typewriter-reveal (demos/ui-entrance/document-typewriter-reveal):
// the real, filled "New tour" dialog is covered block by block with the field's own background and
// revealed left→right (right-anchored cover shrinking, bezier(0.4,0,0.6,1)); one coral caret rides the
// newest block only and fades 2f after it finishes. Camera starts close on the title and pulls back.
import React from 'react';
import { AbsoluteFill, Easing, interpolate, useCurrentFrame } from 'remotion';
import { PageCam, CamKey } from '../lib/PageCam';
import { Kicker } from '../components/Kicker';
import { C } from '../theme';
import layout from '../layout.json';

export const S2_DURATION = 240;

type Block = { x: number; y: number; w: number; h: number; cue: number; wipe: number };
const T = layout.tour;
const REVEAL_EASE = Easing.bezier(0.4, 0, 0.6, 1);

// Budget first (card rule): 4 fields, 5 itinerary lines, 4 highlights, 1 audience ≈ 190f of writing.
const BLOCKS: Block[] = [
  { ...T.fields.title, cue: 10, wipe: 12 },
  { ...T.fields.destination, cue: 26, wipe: 12 },
  { ...T.fields.days, cue: 40, wipe: 4 },
  { ...T.fields.price, cue: 46, wipe: 8 },
  ...T.itinerary.map((l, i) => ({ ...l, cue: 62 + i * 20, wipe: 18 })),
  ...T.highlights.map((l, i) => ({ ...l, cue: 166 + i * 7, wipe: 9 })),
  { ...T.fields.audience, cue: 196, wipe: 12 },
];

const CAM: CamKey[] = [
  { frame: 0, cx: 1000, cy: 345, zoom: 1.6 },
  { frame: 50, cx: 1000, cy: 365, zoom: 1.5 },
  { frame: 150, cx: 1000, cy: 640, zoom: 1.42 },
  { frame: 205, cx: 1000, cy: 560, zoom: 1.14 },
  { frame: 240, cx: 1000, cy: 556, zoom: 1.12 },
];

export const S2Tour: React.FC = () => {
  const f = useCurrentFrame();
  let caret = -1;
  BLOCKS.forEach((b, i) => { if (f >= b.cue && f <= b.cue + b.wipe + 2) caret = i; });
  return (
    <AbsoluteFill>
      <PageCam src="textures/tour-dialog.png" pageH={T.pageH} keys={CAM}>
        {BLOCKS.map((b, i) => {
          const cover = interpolate(f, [b.cue, b.cue + b.wipe], [1, 0], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: REVEAL_EASE });
          const bx = b.x - 3, by = b.y - 2, bw = b.w + 10, bh = b.h + 4;
          const caretH = Math.min(18, b.h - 2);
          return (
            <React.Fragment key={i}>
              {cover > 0 ? (
                <div style={{ position: 'absolute', left: bx, top: by, width: bw, height: bh, overflow: 'hidden' }}>
                  <div style={{ position: 'absolute', right: 0, top: 0, bottom: 0, width: `${cover * 100}%`, background: '#ffffff' }} />
                </div>
              ) : null}
              {i === caret ? (
                <div style={{ position: 'absolute', left: bx + bw * (1 - cover), top: b.y + (b.h - caretH) / 2, width: 2, height: caretH, background: C.coral,
                  opacity: cover > 0 ? 1 : interpolate(f, [b.cue + b.wipe, b.cue + b.wipe + 2], [1, 0], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' }) }} />
              ) : null}
            </React.Fragment>
          );
        })}
      </PageCam>
      <Kicker frame={f} n="01" label="Add your tour" start={14} end={238} style={{ left: 80, bottom: 56 }} />
    </AbsoluteFill>
  );
};
