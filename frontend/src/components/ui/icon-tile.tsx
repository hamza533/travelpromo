import type { LucideIcon } from 'lucide-react';
import { cn } from '@/lib/utils';
import { TONES, type Tone } from '@/lib/tones';

const SIZES = {
  sm: 'size-6 rounded-md [&_svg]:size-3.5',
  md: 'size-8 rounded-lg [&_svg]:size-4',
  lg: 'size-11 rounded-xl [&_svg]:size-5',
  xl: 'size-16 rounded-2xl [&_svg]:size-7',
} as const;

/** A lucide icon on a tinted rounded square — the colored marker for nav items, headers and KPIs. */
export function IconTile({
  icon: Icon,
  tone,
  size = 'md',
  solid = false,
  className,
}: {
  icon: LucideIcon;
  tone: Tone;
  size?: keyof typeof SIZES;
  solid?: boolean;
  className?: string;
}) {
  return (
    <span
      aria-hidden="true"
      className={cn('inline-flex shrink-0 items-center justify-center', SIZES[size], solid ? TONES[tone].solid : TONES[tone].soft, className)}
    >
      <Icon />
    </span>
  );
}
