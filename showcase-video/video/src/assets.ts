// Every file the film uses, under public/. Posts are real renders from the clean "5 Days in Hunza" campaign.
const H = 'media/hunza/round-1-';

export const ASSETS = {
  heroPhoto: 'media/photo-713a5af5b93d4249acaca46f13402115.jpg',
  posts: {
    reelA: `${H}adventure-story.jpg`,
    storyA: `${H}value-story.jpg`,
  },
};

export type OutroEl = { key: string; src: string; w: number; h: number; cx: number; cy: number; rot: number; dx: number; dy: number; radius: number; cue: number; border?: number };

// One representative element per feature, arranged around the wordmark (centre band kept clear).
export const OUTRO_ELEMENTS: OutroEl[] = [
  { key: 'reel', src: `${H}adventure-story.jpg`, w: 230, h: 409, cx: 250, cy: 330, rot: -6, dx: -500, dy: -80, radius: 22, cue: 4, border: 5 },
  { key: 'story', src: `${H}luxury-story.jpg`, w: 230, h: 409, cx: 1670, cy: 320, rot: 5, dx: 500, dy: -60, radius: 22, cue: 7, border: 5 },
  { key: 'carousel', src: `${H}adventure-carousel-2.jpg`, w: 260, h: 325, cx: 520, cy: 860, rot: 4, dx: -420, dy: 320, radius: 16, cue: 10, border: 5 },
  { key: 'image', src: `${H}value-imagepost.jpg`, w: 260, h: 325, cx: 1420, cy: 860, rot: -4, dx: 420, dy: 320, radius: 16, cue: 13, border: 5 },
  { key: 'media1', src: 'textures/media-card-2.png', w: 190, h: 286, cx: 870, cy: 950, rot: -2, dx: 0, dy: 340, radius: 14, cue: 16 },
  { key: 'carousel2', src: `${H}luxury-carousel-2.jpg`, w: 210, h: 262, cx: 720, cy: 170, rot: -3, dx: -120, dy: -300, radius: 14, cue: 19, border: 4 },
  { key: 'value-reel', src: `${H}value-carousel-1.jpg`, w: 210, h: 262, cx: 1210, cy: 160, rot: 3, dx: 120, dy: -300, radius: 14, cue: 22, border: 4 },
  { key: 'media2', src: 'textures/media-card-4.png', w: 190, h: 286, cx: 1080, cy: 955, rot: 2.5, dx: 0, dy: 360, radius: 14, cue: 25 },
];
