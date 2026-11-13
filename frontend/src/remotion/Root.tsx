import type { FC } from 'react';
import { Composition, Still } from 'remotion';
import { sampleStillProps, sampleTourPromoProps } from './sample-props';
import { FEED, STORY, TourCarouselSlide, TourImagePost, TourStory } from './stills';
import { FPS, getTimeline, HEIGHT, WIDTH } from './timeline';
import { TourPromo } from './TourPromo';
import type { TourPromoProps } from './types';

export const RemotionRoot: FC = () => (
  <>
    <Composition
      id="TourPromo"
      component={TourPromo}
      width={WIDTH}
      height={HEIGHT}
      fps={FPS}
      durationInFrames={getTimeline(sampleTourPromoProps).total}
      defaultProps={sampleTourPromoProps}
      calculateMetadata={({ props }: { props: TourPromoProps }) => ({ durationInFrames: getTimeline(props, FPS).total })}
    />
    <Still id="TourImagePost" component={TourImagePost} width={FEED.width} height={FEED.height} defaultProps={sampleStillProps} />
    <Still id="TourCarouselSlide" component={TourCarouselSlide} width={FEED.width} height={FEED.height} defaultProps={{ ...sampleStillProps, slideIndex: 0 }} />
    <Still id="TourStory" component={TourStory} width={STORY.width} height={STORY.height} defaultProps={sampleStillProps} />
  </>
);
