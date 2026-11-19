// SFX cue sheet — pinned RELATIVE to each shot's start (sound-design §4.5), one entry per on-screen action.
// Real-object / cinematic vocabulary only (no synthetic UI tones, sound-design §3.3).
export type Cue = { shot: string; at: number; src: string; vol: number; dur?: number; note: string };

export const SFX: Cue[] = [
  // 1 hook
  { shot: 'hook', at: 0, src: 'transition-soft', vol: 0.14, note: 'open' },
  { shot: 'hook', at: 50, src: 'swoosh-quick', vol: 0.22, note: 'post 1 rises' },
  { shot: 'hook', at: 62, src: 'swoosh-quick', vol: 0.18, note: 'post 2 rises' },
  { shot: 'hook', at: 116, src: 'air-woosh-quick', vol: 0.16, note: 'post lifts' },
  { shot: 'hook', at: 176, src: 'light-transition-magic', vol: 0.32, dur: 80, note: 'light leak' },
  // 2 tour form writes itself
  { shot: 'tour', at: 10, src: 'keyboard', vol: 0.32, dur: 46, note: 'fields typed' },
  { shot: 'tour', at: 62, src: 'keyboard', vol: 0.3, dur: 98, note: 'itinerary typed' },
  { shot: 'tour', at: 166, src: 'keyboard', vol: 0.24, dur: 42, note: 'highlights + audience' },
  // 3 builder tour: a soft move then a click per stop
  ...[72, 134, 196].map((t, i) => ({ shot: 'builder', at: t, src: 'switch-click-quick', vol: 0.4 - i * 0.04, note: 'select' })),
  { shot: 'builder', at: 258, src: 'click-camera', vol: 0.5, note: 'Generate' },
  // 4 posts stream in
  { shot: 'stream', at: 26, src: 'transition-soft', vol: 0.28, note: 'AI pick lands' },
  ...[62, 76, 88].map((t, i) => ({ shot: 'stream', at: t, src: 'pop', vol: 0.36 - i * 0.05, note: `draft ${i + 1}` })),
  { shot: 'stream', at: 112, src: 'chime-crystal', vol: 0.22, note: 'round complete' },
  // 5 hero Reel: lift / beam / reseat
  { shot: 'hero', at: 42, src: 'whoosh-big', vol: 0.34, note: 'card rises' },
  { shot: 'hero', at: 58, src: 'sparkle', vol: 0.26, dur: 80, note: 'perimeter beam' },
  { shot: 'hero', at: 166, src: 'transition-snap', vol: 0.4, note: 'reseat' },
  // 6 route + converge
  { shot: 'footage', at: 10, src: 'pen-write-paper', vol: 0.16, dur: 176, note: 'route draws' },
  ...[36, 84, 132, 180].map((t, i) => ({ shot: 'footage', at: t, src: 'pop', vol: 0.34 - i * 0.03, note: `stop ${i + 1}` })),
  { shot: 'footage', at: 196, src: 'whoosh-fast', vol: 0.3, note: 'stops converge' },
  { shot: 'footage', at: 246, src: 'transition-snap', vol: 0.32, note: 'absorbed into the Reel' },
  // 7 revise
  { shot: 'revise', at: 18, src: 'keyboard', vol: 0.28, dur: 40, note: 'request typed' },
  { shot: 'revise', at: 62, src: 'click-camera', vol: 0.45, note: 'Send' },
  { shot: 'revise', at: 92, src: 'whoosh-fast', vol: 0.28, note: 'slider fling' },
  { shot: 'revise', at: 106, src: 'switch-tap', vol: 0.22, note: 'bounce' },
  // 8 schedule & publish
  { shot: 'publish', at: 8, src: 'air-woosh-quick', vol: 0.14, note: 'cursor in' },
  { shot: 'publish', at: 56, src: 'switch-click-quick', vol: 0.36, note: 'grab' },
  { shot: 'publish', at: 60, src: 'swoosh-slow', vol: 0.18, dur: 50, note: 'drag' },
  { shot: 'publish', at: 110, src: 'click-camera', vol: 0.55, note: 'drop' },
  { shot: 'publish', at: 191, src: 'sparkle-poof-hit', vol: 0.42, note: 'published burst' },
  { shot: 'publish', at: 206, src: 'pop', vol: 0.3, note: 'tag' },
  { shot: 'publish', at: 217, src: 'pop', vol: 0.24, note: 'ad tag' },
  // 9 bento
  ...[0, 1, 2, 3].map((i) => ({ shot: 'montage', at: 16 + i * 12, src: 'sparkle-touch', vol: 0.2 - i * 0.02, note: `tile ${i + 1}` })),
  // 10 outro: riser → impact → sparkle (sound-design §4.3)
  { shot: 'outro', at: 0, src: 'riser-cine', vol: 0.3, dur: 60, note: 'assemble' },
  { shot: 'outro', at: 42, src: 'impact-deep-whoosh', vol: 0.5, note: 'wordmark stamp' },
  { shot: 'outro', at: 62, src: 'sparkle', vol: 0.32, dur: 90, note: 'rule' },
];
