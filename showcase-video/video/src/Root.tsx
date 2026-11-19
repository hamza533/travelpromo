import React from 'react';
import { Composition } from 'remotion';
import { Main, MainProps, TOTAL } from './Main';

// Two deliverables from one timeline (pipeline rule): with music, and without (SFX + voice kept).
export const Root: React.FC = () => (
  <>
    <Composition id="Showcase" component={Main} durationInFrames={TOTAL} fps={30} width={1920} height={1080} defaultProps={{ bgm: true, voice: true } satisfies MainProps} />
    <Composition id="ShowcaseNoMusic" component={Main} durationInFrames={TOTAL} fps={30} width={1920} height={1080} defaultProps={{ bgm: false, voice: true } satisfies MainProps} />
  </>
);
