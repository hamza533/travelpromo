'use client';

import { Player } from '@remotion/player';
import { useMemo } from 'react';
import { sampleTourPromoProps } from '@/remotion/sample-props';
import { FPS, getTimeline, HEIGHT, WIDTH } from '@/remotion/timeline';
import { TourPromo } from '@/remotion/TourPromo';
import type { BrandKitProps } from '@/remotion/types';

/**
 * Live preview of the real TourPromo composition (the same code the renderer turns into MP4s)
 * with sample tour content and the brand kit being edited.
 */
export default function BrandPreview({ brandKit }: { brandKit: BrandKitProps }) {
  const inputProps = useMemo(() => ({ ...sampleTourPromoProps, brandKit }), [brandKit]);

  return (
    <Player
      component={TourPromo}
      inputProps={inputProps}
      durationInFrames={getTimeline(inputProps, FPS).total}
      fps={FPS}
      compositionWidth={WIDTH}
      compositionHeight={HEIGHT}
      controls
      loop
      autoPlay
      initiallyMuted
      clickToPlay
      style={{ width: '100%', aspectRatio: `${WIDTH} / ${HEIGHT}`, borderRadius: 12, overflow: 'hidden' }}
    />
  );
}
