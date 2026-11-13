import { Audio } from '@remotion/media';
import { linearTiming, TransitionSeries } from '@remotion/transitions';
import { fade } from '@remotion/transitions/fade';
import type { FC } from 'react';
import { AbsoluteFill, interpolate, Sequence, useVideoConfig } from 'remotion';
import { brandCssVariables, fontStack, useBrandFont } from './brand';
import { AnimatedCaption, IntroScene, KenBurnsMedia, LogoCorner, OutroScene, PriceBadge } from './scenes';
import { getTimeline, TRANSITION_FRAMES } from './timeline';
import type { TourPromoProps } from './types';

/** 9:16 tour promo: hook intro → Ken Burns media scenes with captions → branded outro. */
export const TourPromo: FC<TourPromoProps> = (props) => {
  const { fps } = useVideoConfig();
  const timeline = getTimeline(props, fps);
  useBrandFont(props.brandKit.fontFamily);

  const transition = (key: string) => (
    <TransitionSeries.Transition
      key={key}
      presentation={fade()}
      timing={linearTiming({ durationInFrames: TRANSITION_FRAMES })}
    />
  );

  return (
    <AbsoluteFill
      style={{
        ...brandCssVariables(props.brandKit),
        backgroundColor: 'var(--brand-secondary)',
        fontFamily: fontStack(props.brandKit.fontFamily),
      }}
    >
      <TransitionSeries>
        <TransitionSeries.Sequence durationInFrames={timeline.intro}>
          <IntroScene
            asset={props.media[0]}
            hook={props.hook}
            destination={props.destination}
            durationInFrames={timeline.intro}
          />
        </TransitionSeries.Sequence>

        {timeline.sceneDurations.flatMap((duration, i) => [
          transition(`transition-${i}`),
          <TransitionSeries.Sequence key={`scene-${i}`} durationInFrames={duration}>
            <KenBurnsMedia asset={props.media[timeline.sceneMediaIndexes[i]]} index={i + 1} durationInFrames={duration} />
            {props.captions.length > 0 && <AnimatedCaption text={props.captions[i % props.captions.length]} />}
          </TransitionSeries.Sequence>,
        ])}

        {transition('transition-outro')}
        <TransitionSeries.Sequence durationInFrames={timeline.outro}>
          <OutroScene {...props} />
        </TransitionSeries.Sequence>
      </TransitionSeries>

      {/* Persistent overlays during the media part (the outro shows its own branding). */}
      <Sequence from={0} durationInFrames={timeline.outroStart}>
        <LogoCorner brand={props.brandKit} />
      </Sequence>
      <Sequence from={timeline.firstSceneStart} durationInFrames={timeline.outroStart - timeline.firstSceneStart}>
        <PriceBadge priceFrom={props.priceFrom} currency={props.currency} durationDays={props.durationDays} priceBasis={props.priceBasis} />
      </Sequence>

      {props.musicUrl && (
        <Audio
          src={props.musicUrl}
          loop // a track shorter than the video starts again instead of going silent
          volume={(f) =>
            interpolate(f, [0, fps, timeline.total - 2 * fps, timeline.total], [0, 0.8, 0.8, 0], {
              extrapolateLeft: 'clamp',
              extrapolateRight: 'clamp',
            })
          }
        />
      )}
    </AbsoluteFill>
  );
};
