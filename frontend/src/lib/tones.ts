/**
 * The app's color vocabulary. Every colored chip, icon tile and accent bar picks one of these
 * tones, so a hue means the same thing everywhere (violet = Reel, sky = scheduled, …).
 * Class strings are written out in full so Tailwind can see them.
 */
export type Tone = 'teal' | 'coral' | 'violet' | 'sky' | 'amber' | 'pink' | 'emerald' | 'slate' | 'red' | 'orange' | 'gray';

type ToneClasses = {
  /** Tinted background + matching text: badges, icon tiles. */
  soft: string;
  /** Saturated fill with white text. */
  solid: string;
  /** Just the hue as a background: accent bars, dots. */
  bar: string;
  /** Text / icon color on a neutral surface. */
  text: string;
  /** Hairline in the hue, for selected states. */
  ring: string;
};

export const TONES: Record<Tone, ToneClasses> = {
  teal: {
    soft: 'bg-teal-100 text-teal-800 dark:bg-teal-400/15 dark:text-teal-300',
    solid: 'bg-teal-600 text-white dark:bg-teal-500',
    bar: 'bg-teal-500',
    text: 'text-teal-600 dark:text-teal-400',
    ring: 'ring-teal-500/60',
  },
  coral: {
    soft: 'bg-coral-100 text-coral-800 dark:bg-coral-400/15 dark:text-coral-300',
    solid: 'bg-coral-500 text-white',
    bar: 'bg-coral-500',
    text: 'text-coral-600 dark:text-coral-400',
    ring: 'ring-coral-500/60',
  },
  violet: {
    soft: 'bg-violet-100 text-violet-800 dark:bg-violet-400/15 dark:text-violet-300',
    solid: 'bg-violet-600 text-white dark:bg-violet-500',
    bar: 'bg-violet-500',
    text: 'text-violet-600 dark:text-violet-400',
    ring: 'ring-violet-500/60',
  },
  sky: {
    soft: 'bg-sky-100 text-sky-800 dark:bg-sky-400/15 dark:text-sky-300',
    solid: 'bg-sky-600 text-white dark:bg-sky-500',
    bar: 'bg-sky-500',
    text: 'text-sky-600 dark:text-sky-400',
    ring: 'ring-sky-500/60',
  },
  amber: {
    soft: 'bg-amber-100 text-amber-900 dark:bg-amber-400/15 dark:text-amber-300',
    solid: 'bg-amber-500 text-amber-950',
    bar: 'bg-amber-400',
    text: 'text-amber-600 dark:text-amber-400',
    ring: 'ring-amber-500/60',
  },
  pink: {
    soft: 'bg-pink-100 text-pink-800 dark:bg-pink-400/15 dark:text-pink-300',
    solid: 'bg-pink-600 text-white dark:bg-pink-500',
    bar: 'bg-pink-500',
    text: 'text-pink-600 dark:text-pink-400',
    ring: 'ring-pink-500/60',
  },
  emerald: {
    soft: 'bg-emerald-100 text-emerald-800 dark:bg-emerald-400/15 dark:text-emerald-300',
    solid: 'bg-emerald-600 text-white dark:bg-emerald-500',
    bar: 'bg-emerald-500',
    text: 'text-emerald-600 dark:text-emerald-400',
    ring: 'ring-emerald-500/60',
  },
  slate: {
    soft: 'bg-slate-200/70 text-slate-700 dark:bg-slate-400/15 dark:text-slate-300',
    solid: 'bg-slate-700 text-white dark:bg-slate-500',
    bar: 'bg-slate-500',
    text: 'text-slate-600 dark:text-slate-400',
    ring: 'ring-slate-500/60',
  },
  red: {
    soft: 'bg-red-100 text-red-800 dark:bg-red-400/15 dark:text-red-300',
    solid: 'bg-red-600 text-white dark:bg-red-500',
    bar: 'bg-red-500',
    text: 'text-red-600 dark:text-red-400',
    ring: 'ring-red-500/60',
  },
  orange: {
    soft: 'bg-orange-100 text-orange-800 dark:bg-orange-400/15 dark:text-orange-300',
    solid: 'bg-orange-500 text-white',
    bar: 'bg-orange-500',
    text: 'text-orange-600 dark:text-orange-400',
    ring: 'ring-orange-500/60',
  },
  gray: {
    soft: 'bg-muted text-muted-foreground',
    solid: 'bg-foreground/70 text-background',
    bar: 'bg-muted-foreground/50',
    text: 'text-muted-foreground',
    ring: 'ring-border',
  },
};
