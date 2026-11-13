import type { TourPromoProps } from './types';

export const FPS = 30;
export const WIDTH = 1080;
export const HEIGHT = 1920;
export const TRANSITION_FRAMES = 15;

const INTRO_SECONDS = 3;
const OUTRO_SECONDS = 3.5;
const MIN_SCENE_SECONDS = 2.5;
const MAX_SCENE_SECONDS = 5;

export type Timeline = {
  intro: number;
  outro: number;
  /** Duration of each media scene after the intro (media[0] plays under the intro). */
  sceneDurations: number[];
  sceneMediaIndexes: number[];
  /** Global frame where the first media scene starts (overlapping the intro transition). */
  firstSceneStart: number;
  outroStart: number;
  total: number;
};

/**
 * Scene layout: intro hook (over media[0]) → one scene per remaining media item → outro,
 * cross-faded. Scene length stretches to hit `targetDurationSeconds` within sane bounds.
 * Shared by calculateMetadata, the component and the frontend Player so all agree on length.
 */
export function getTimeline(props: Pick<TourPromoProps, 'media' | 'targetDurationSeconds'>, fps = FPS): Timeline {
  const intro = Math.round(INTRO_SECONDS * fps);
  const outro = Math.round(OUTRO_SECONDS * fps);
  const mediaCount = props.media.length;
  const sceneCount = Math.max(1, mediaCount - 1);
  const transitions = (sceneCount + 1) * TRANSITION_FRAMES;

  const target = (props.targetDurationSeconds ?? 20) * fps;
  const perScene = Math.round(Math.min(
    MAX_SCENE_SECONDS * fps,
    Math.max(MIN_SCENE_SECONDS * fps, (target - intro - outro + transitions) / sceneCount),
  ));

  const sceneDurations = Array.from({ length: sceneCount }, () => perScene);
  const sceneMediaIndexes = sceneDurations.map((_, i) => (mediaCount > 1 ? i + 1 : 0));
  const total = intro + perScene * sceneCount + outro - transitions;

  return {
    intro,
    outro,
    sceneDurations,
    sceneMediaIndexes,
    firstSceneStart: intro - TRANSITION_FRAMES,
    outroStart: total - outro,
    total,
  };
}
