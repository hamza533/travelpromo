// Shot 4 · Posts appear as they're made — ai-stream-response (demos/interaction/ai-stream-response/StreamResponse.tsx):
// real studio backplate with its dynamic regions hidden, then refilled in their real slots: the "summary" (the AI-pick
// preview) lands first with a short wipe, holds ≥12f, then draft rows stream in (y 18→0, blur 6→0, 12f,
// bezier(0.2,0.75,0.25,1)) with their score chips lagging 3f; one panel-level completion pulse, then stillness.
import React from 'react';
import { AbsoluteFill, Easing, Img, interpolate, staticFile, useCurrentFrame } from 'remotion';
import { PageCam, CamKey } from '../lib/PageCam';
import { Kicker } from '../components/Kicker';
import { C, MONO } from '../theme';
import layout from '../layout.json';

export const S4_DURATION = 240;
const S = layout.studio.image;
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;
const ease = Easing.bezier(0.2, 0.75, 0.25, 1);

// Regions read off the captured page (CSS px).
const PREVIEW = { x: 831, y: 217, w: 448, h: 556 };
const CHIPS = { x: 870, y: 790, w: 372, h: 42 };
const INSIGHT = { x: 1390, y: 158, w: 300, h: 92 };
const COPY = { x: 1390, y: 340, w: 292, h: 316 };
const ROW_CUES = [62, 76, 88];
const SUMMARY = 28;
const DONE = 112;

const CAM: CamKey[] = [
  { frame: 0, cx: 1010, cy: 500, zoom: 1.2 },
  { frame: 240, cx: 1000, cy: 492, zoom: 1.12 },
];

const Cover: React.FC<{ r: { x: number; y: number; w: number; h: number }; o: number; radius?: number }> = ({ r, o, radius = 8 }) =>
  o > 0 ? <div style={{ position: 'absolute', left: r.x, top: r.y, width: r.w, height: r.h, background: '#fff', opacity: o, borderRadius: radius }} /> : null;

export const S4Stream: React.FC = () => {
  const f = useCurrentFrame();
  const summary = interpolate(f, [SUMMARY, SUMMARY + 14], [0, 1], { ...cl, easing: ease });
  const insight = interpolate(f, [100, 112], [0, 1], { ...cl, easing: ease });
  const copy = interpolate(f, [104, 118], [0, 1], { ...cl, easing: ease });
  const complete = interpolate(f, [DONE, DONE + 10], [0, 1], { ...cl, easing: ease });
  const pulse = interpolate(f, [DONE + 6, DONE + 11, DONE + 16], [0, 0.55, 0], cl);
  const shimmer = ((f * 14) % 900) - 300;

  return (
    <AbsoluteFill>
      <PageCam src="textures/studio-image.png" pageH={S.pageH} keys={CAM}>
        {/* preview: skeleton while generating, then the AI-pick post wipes in */}
        <div style={{ position: 'absolute', left: PREVIEW.x, top: PREVIEW.y, width: PREVIEW.w, height: PREVIEW.h, borderRadius: 18, overflow: 'hidden',
          clipPath: `inset(0 0 0 ${100 * summary}%)`, background: 'oklch(0.965 0.006 200)' }}>
          <div style={{ position: 'absolute', top: 0, bottom: 0, left: shimmer, width: 240, background: 'linear-gradient(90deg, transparent, oklch(1 0 0 / 0.7), transparent)' }} />
        </div>
        {/* draft rows: hide the captured rows, stream the real cut-outs back into their slots */}
        {S.drafts.map((r, i) => {
          const body = interpolate(f, [ROW_CUES[i], ROW_CUES[i] + 12], [0, 1], { ...cl, easing: ease });
          return (
            <React.Fragment key={i}>
              <Cover r={{ x: r.x - 2, y: r.y - 2, w: r.w + 4, h: r.h + 4 }} o={1} radius={10} />
              <Img src={staticFile(`textures/studio-image-draft-${i + 1}.png`)} style={{ position: 'absolute', left: r.x, top: r.y, width: r.w, height: r.h,
                opacity: body, transform: `translateY(${18 * (1 - body)}px)`, filter: `blur(${6 * (1 - body)}px)` }} />
            </React.Fragment>
          );
        })}
        {/* score chips under the preview lag their rows by 3f (status lags body) */}
        <div style={{ position: 'absolute', left: CHIPS.x, top: CHIPS.y, width: CHIPS.w, height: CHIPS.h, background: '#fff',
          clipPath: `inset(0 0 0 ${100 * interpolate(f, [ROW_CUES[0] + 3, ROW_CUES[2] + 15], [0, 1], { ...cl, easing: ease })}%)` }} />
        <Cover r={INSIGHT} o={1 - insight} />
        <Cover r={COPY} o={1 - copy} />
        {/* panel-level completion pulse (once) */}
        <div style={{ position: 'absolute', left: PREVIEW.x - 4, top: PREVIEW.y - 4, width: PREVIEW.w + 8, height: PREVIEW.h + 8, borderRadius: 22,
          boxShadow: `0 0 0 4px oklch(0.704 0.14 182.5 / ${pulse}), 0 0 40px oklch(0.704 0.14 182.5 / ${pulse * 0.6})` }} />
        {/* status pill: "Generating…" until the round completes, then the real "Ready for review" */}
        <div style={{ position: 'absolute', left: S.status.x - 2, top: S.status.y - 2, width: S.status.w + 30, height: S.status.h + 4, borderRadius: 999,
          background: C.canvas, opacity: 1 - complete }}>
          <div style={{ position: 'absolute', left: 2, top: 2, height: S.status.h, padding: '0 10px', borderRadius: 999, background: C.tealSoft, color: C.tealInk,
            font: `500 12px/${S.status.h}px ${MONO}`, display: 'flex', alignItems: 'center', gap: 6, whiteSpace: 'nowrap' }}>
            <span style={{ width: 7, height: 7, borderRadius: 9, background: C.teal, opacity: 0.4 + 0.6 * Math.abs(Math.sin(f / 6)) }} />
            Generating {Math.min(12, Math.floor(interpolate(f, [SUMMARY, DONE], [1, 12], cl)))} of 12
          </div>
        </div>
      </PageCam>
      <Kicker frame={f} n="03" label="Generate" start={8} end={238} style={{ left: 80, bottom: 56 }} />
    </AbsoluteFill>
  );
};
