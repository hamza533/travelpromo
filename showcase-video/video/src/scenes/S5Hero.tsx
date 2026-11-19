// Shot 5 · Hero Reel — spotlight-hero-card (demos/opening/spotlight-hero-card/SpotlightHeroCard.tsx):
// wandering spotlight locks onto the Reel preview, camera pushes to an oblique side view (rotY-led), the card rises
// with overshoot, hovers (sin bob) while the REAL generated Reel plays inside it, a perimeter beam runs twice (fast/bright,
// then slow/faint), a 3D note floats beside it, then it reseats with a tiny press and everything locks still.
import React from 'react';
import { AbsoluteFill, Easing, interpolate, OffthreadVideo, Sequence, staticFile, useCurrentFrame } from 'remotion';
import { PageCam, CamKey } from '../lib/PageCam';
import { C, MONO, SANS } from '../theme';
import layout from '../layout.json';

export const S5_DURATION = 210;
const S = layout.studio.reel;
const cl = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;
const CARD = { x: 880, y: 217, w: 352, h: 618 };
const MCX = CARD.x + CARD.w / 2;
const MCY = CARD.y + CARD.h / 2;
const R = 22;
const RISE = 46, RESEAT = 150;

const CAM: CamKey[] = [
  { frame: 0, cx: 1080, cy: 520, zoom: 1.0, rotX: 0, rotY: 0, rotZ: 0, persp: 1400 },
  { frame: 24, cx: 1080, cy: 520, zoom: 1.0, rotX: 0, rotY: 0, rotZ: 0, persp: 1400 },
  { frame: 44, cx: MCX - 40, cy: MCY, zoom: 1.5, rotX: 6, rotY: 24, rotZ: 1.5, persp: 1400 },
  { frame: 210, cx: MCX - 40, cy: MCY, zoom: 1.5, rotX: 6, rotY: 24, rotZ: 1.5, persp: 1400 },
];
const PUSH = Easing.bezier(0.35, 0, 0.2, 1);
const POP = Easing.bezier(0.2, 1.25, 0.3, 1);
const SEAT = Easing.bezier(0.4, 0, 0.3, 1.05);

export const S5Hero: React.FC = () => {
  const f = useCurrentFrame();
  const se = Easing.bezier(0.4, 0, 0.3, 1);
  const spotX = interpolate(f, [2, 8, 16, 24, 32, 44], [30, 30, 72, 44, 52, 50], { ...cl, easing: se });
  const spotY = interpolate(f, [2, 8, 16, 24, 32, 44], [28, 28, 42, 62, 60, 50], { ...cl, easing: se });
  const spotOn = interpolate(f, [0, 8], [0, 1], cl) * (1 - interpolate(f, [RESEAT + 18, RESEAT + 34], [0, 1], cl));
  const pool = interpolate(f, [22, 32, 44], [640, 460, 400], { ...cl, easing: se }) * (1 + interpolate(f, [32, 36, 41], [0, 0.06, 0], cl));
  const vignette = interpolate(f, [22, 32, 44], [0.14, 0.3, 0.38], cl) * spotOn;
  const rise = interpolate(f, [RISE, RISE + 10], [0, 1], { ...cl, easing: POP });
  const reseat = interpolate(f, [RESEAT, RESEAT + 18], [0, 1], { ...cl, easing: SEAT });
  const lift = rise * (1 - reseat);
  const bob = Math.sin(((f - RISE - 10) / 40) * Math.PI * 2) * 4 * lift;
  const z = 110 * lift + bob;
  const press = interpolate(f, [RESEAT + 14, RESEAT + 17, RESEAT + 18], [1, 0.997, 1], cl);
  const shadow = `0 ${8 * lift}px ${10 + 12 * lift}px oklch(0.2 0.02 230 / ${0.18 * lift}), 0 ${46 * lift}px ${90 * lift}px oklch(0.2 0.02 230 / ${0.24 * lift})`;
  const slotVis = Math.min(1, rise * 2) * (1 - reseat);
  const landPulse = interpolate(f, [RESEAT + 14, RESEAT + 18, RESEAT + 22], [0, 1, 0], cl);
  const b1 = interpolate(f, [RISE + 12, RISE + 26], [0, 1], cl), b1On = f >= RISE + 11 && f <= RISE + 27;
  const b2 = interpolate(f, [RISE + 32, RISE + 52], [0, 1], { ...cl, easing: Easing.bezier(0.4, 0, 0.4, 1) }), b2On = f >= RISE + 31 && f <= RISE + 53;
  const trail = interpolate(f, [RISE + 52, RISE + 64], [0.35, 0], cl);
  const noteIn = interpolate(f, [RISE + 14, RISE + 24], [0, 1], { ...cl, easing: Easing.bezier(0.2, 0.75, 0.3, 1) });
  const noteOut = interpolate(f, [RESEAT - 10, RESEAT], [1, 0], cl);
  const note = noteIn * noteOut;
  const noteZ = 92 + Math.sin(((f - RISE) / 44) * Math.PI * 2) * 3;
  const hl = interpolate(f, [RISE + 28, RISE + 40], [0, 1], { ...cl, easing: Easing.bezier(0.3, 0, 0.2, 1) });
  const bw = CARD.w + 8, bh = CARD.h + 8;

  return (
    <AbsoluteFill style={{ background: C.canvas }}>
      <PageCam src="textures/studio-reel.png" pageH={S.pageH} keys={CAM} ease={PUSH}>
        <div style={{ transformStyle: 'preserve-3d' }}>
          {slotVis > 0.02 ? (
            <div style={{ position: 'absolute', left: CARD.x - 2, top: CARD.y - 2, width: CARD.w + 4, height: CARD.h + 4, borderRadius: R, background: C.canvas, opacity: slotVis,
              boxShadow: `inset 0 0 26px oklch(0.665 0.18 35 / ${0.12})` }}>
              <div style={{ position: 'absolute', inset: 0, borderRadius: R, border: `1.5px solid ${C.coral}`, opacity: Math.min(1, 0.4 * (1 - reseat)) + landPulse * 0.6 }} />
            </div>
          ) : null}
          <div style={{ position: 'absolute', left: CARD.x, top: CARD.y, width: CARD.w, height: CARD.h, transform: `translateZ(${z}px) scale(${press})`, transformStyle: 'preserve-3d' }}>
            <div style={{ position: 'absolute', inset: 0, borderRadius: R, overflow: 'hidden', border: `4px solid ${C.coral}`, background: '#111', boxShadow: f >= RESEAT + 18 ? 'none' : shadow }}>
              <div style={{ position: 'absolute', left: -CARD.x - 4, top: -CARD.y - 4, width: 1920, height: S.pageH, backgroundImage: `url(${staticFile('textures/studio-reel.png')})`, backgroundSize: '1920px auto' }} />
              <Sequence from={RISE - 6} layout="none">
                <OffthreadVideo src={staticFile('media/hunza/round-2-adventure.mp4')} muted startFrom={30} style={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }} />
              </Sequence>
              <div style={{ position: 'absolute', inset: 0, background: 'linear-gradient(160deg, rgba(255,255,255,0.4), transparent 40%)', opacity: lift }} />
            </div>
            {(b1On || b2On) && lift > 0.4 ? (
              <svg width={bw} height={bh} viewBox={`0 0 ${bw} ${bh}`} style={{ position: 'absolute', left: -4, top: -4, overflow: 'visible', opacity: b1On ? 1 : 0.62,
                filter: `drop-shadow(0 0 6px ${C.coral}) drop-shadow(0 0 18px rgba(255,236,220,0.55))` }}>
                {[{ c: C.coral, w: b1On ? 5 : 3.5 }, { c: 'rgba(255,248,240,0.98)', w: b1On ? 2.5 : 1.75 }].map((s, i) => (
                  <rect key={i} x={2} y={2} width={bw - 4} height={bh - 4} rx={R} fill="none" stroke={s.c} strokeWidth={s.w} strokeLinecap="round"
                    pathLength={1} strokeDasharray="0.14 1" strokeDashoffset={-(b1On ? b1 : b2)} />
                ))}
              </svg>
            ) : null}
            {trail > 0.01 ? <div style={{ position: 'absolute', inset: -4, borderRadius: R + 4, border: `1.5px solid ${C.coral}`, opacity: trail }} /> : null}
          </div>
          {/* 3D note in the same camera space, left of the card */}
          {note > 0.01 ? (
            <div style={{ position: 'absolute', left: CARD.x - 330, top: MCY - 110, width: 270, padding: '18px 22px', borderRadius: 16, background: 'oklch(1 0 0 / 0.94)', boxShadow: '0 24px 60px -20px oklch(0.2 0.02 230 / 0.35), 0 0 0 1px oklch(0.91 0.01 210)', transform: `translateZ(${noteZ}px)`, opacity: note, fontFamily: SANS }}>
              <div style={{ fontFamily: MONO, fontSize: 13, letterSpacing: '0.14em', textTransform: 'uppercase', color: C.coralDeep }}>AI pick · Adventure</div>
              <div style={{ marginTop: 8, fontSize: 34, fontWeight: 650, lineHeight: 1.08, letterSpacing: '-0.02em', color: C.ink }}>
                Scored <span style={{ position: 'relative' }}>
                  <span style={{ position: 'absolute', left: -4, right: -4, bottom: 2, height: 14, background: 'oklch(0.9 0.08 45)', transform: `scaleX(${hl})`, transformOrigin: 'left', zIndex: -1 }} />92
                </span><br />and ready to post.
              </div>
            </div>
          ) : null}
        </div>
      </PageCam>
      {/* spotlight pool + vignette */}
      <AbsoluteFill style={{ pointerEvents: 'none', opacity: spotOn,
        background: `radial-gradient(${pool}px ${pool * 0.8}px at ${spotX}% ${spotY}%, transparent 40%, oklch(0.2 0.02 230 / ${vignette}) 100%)` }} />
    </AbsoluteFill>
  );
};
