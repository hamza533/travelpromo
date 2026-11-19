// The film. SHOTS is the single source of truth for timing (captions, SFX and transitions derive from it).
import React from 'react';
import { AbsoluteFill, Audio, getStaticFiles, Sequence, staticFile, useCurrentFrame } from 'remotion';
import { SFX } from './sfx';
import { VO } from './voice';
import voFrames from './vo-frames.json';
const VO_FRAMES = voFrames as Record<string, number>;
import { LightLeak, leakPageFilter } from './components/LightLeak';
import { S1Hook, S1_DURATION } from './scenes/S1Hook';
import { S2Tour, S2_DURATION } from './scenes/S2Tour';
import { S3Builder, S3_DURATION } from './scenes/S3Builder';
import { S4Stream, S4_DURATION } from './scenes/S4Stream';
import { S5Hero, S5_DURATION } from './scenes/S5Hero';
import { S6Footage, S6_DURATION } from './scenes/S6Footage';
import { S7Revise, S7_DURATION } from './scenes/S7Revise';
import { S8Publish, S8_DURATION } from './scenes/S8Publish';
import { S9Montage, S9_DURATION } from './scenes/S9Montage';
import { S10Outro, S10_DURATION } from './scenes/S10Outro';
import { C } from './theme';

type Shot = { id: string; from: number; dur: number; Comp: React.FC };

const seq = (list: Omit<Shot, 'from'>[]): Shot[] => {
  let t = 0;
  return list.map((s) => { const shot = { ...s, from: t }; t += s.dur; return shot; });
};

export const SHOTS = seq([
  { id: 'hook', dur: S1_DURATION, Comp: S1Hook },
  { id: 'tour', dur: S2_DURATION, Comp: S2Tour },
  { id: 'builder', dur: S3_DURATION, Comp: S3Builder },
  { id: 'stream', dur: S4_DURATION, Comp: S4Stream },
  { id: 'hero', dur: S5_DURATION, Comp: S5Hero },
  { id: 'footage', dur: S6_DURATION, Comp: S6Footage },
  { id: 'revise', dur: S7_DURATION, Comp: S7Revise },
  { id: 'publish', dur: S8_DURATION, Comp: S8Publish },
  { id: 'montage', dur: S9_DURATION, Comp: S9Montage },
  { id: 'outro', dur: S10_DURATION, Comp: S10Outro },
]);

export const TOTAL = SHOTS.reduce((n, s) => n + s.dur, 0);
export const LEAK_PEAK = SHOTS[1]?.from ?? S1_DURATION; // the light leak hides the hook → tour cut

const startOf = (id: string) => SHOTS.find((s) => s.id === id)!.from;
const hasFile = (p: string) => getStaticFiles().some((s) => s.name === p);
const voFile = (shot: string) => `audio/vo/${shot}.wav`;

export type MainProps = { bgm: boolean; voice: boolean };

export const Main: React.FC<MainProps> = ({ bgm, voice }) => {
  const f = useCurrentFrame();

  // Duck the music under the narration (spans come from the recorded line lengths, measured at build time).
  const spans = VO.map((l) => ({ from: startOf(l.shot) + l.at, to: startOf(l.shot) + l.at + (VO_FRAMES[l.shot] ?? 0) }));
  const musicVol = (frame: number) => {
    const speaking = voice && spans.some((s) => frame >= s.from - 6 && frame <= s.to + 6);
    const fadeIn = Math.min(1, frame / 30), fadeOut = Math.min(1, (TOTAL - frame) / 45);
    return (speaking ? 0.07 : 0.16) * fadeIn * fadeOut;
  };
  return (
    <AbsoluteFill style={{ background: C.canvas }}>
      <AbsoluteFill style={{ filter: leakPageFilter(f, LEAK_PEAK) }}>
        {SHOTS.map(({ id, from, dur, Comp }) => (
          <Sequence key={id} from={from} durationInFrames={dur} name={id}>
            <Comp />
          </Sequence>
        ))}
      </AbsoluteFill>
      <LightLeak frame={f} peak={LEAK_PEAK} />

      {SFX.map((c, i) => (
        <Sequence key={`sfx${i}`} from={startOf(c.shot) + c.at} durationInFrames={c.dur ?? 90} name={`sfx ${c.note}`} layout="none">
          <Audio src={staticFile(`audio/${c.src}.mp3`)} volume={c.vol} />
        </Sequence>
      ))}
      {voice ? VO.filter((l) => hasFile(voFile(l.shot))).map((l) => (
        <Sequence key={`vo-${l.shot}`} from={startOf(l.shot) + l.at} name={`vo ${l.shot}`} layout="none">
          <Audio src={staticFile(voFile(l.shot))} volume={1} />
        </Sequence>
      )) : null}
      {bgm && hasFile('audio/music.mp3') ? <Audio src={staticFile('audio/music.mp3')} volume={musicVol} /> : null}
    </AbsoluteFill>
  );
};
