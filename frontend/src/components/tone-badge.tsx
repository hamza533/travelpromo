import type { LucideIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';
import { TONES, type Tone } from '@/lib/tones';

/** Tinted pill with an optional icon. `pulse` adds a live dot for in-flight states. */
export function ToneBadge({
  tone,
  icon: Icon,
  spin,
  pulse,
  className,
  children,
}: {
  tone: Tone;
  icon?: LucideIcon;
  spin?: boolean;
  pulse?: boolean;
  className?: string;
  children: ReactNode;
}) {
  return (
    <span
      className={cn(
        'inline-flex h-5.5 w-fit shrink-0 items-center gap-1 rounded-full px-2 text-xs font-medium whitespace-nowrap',
        TONES[tone].soft,
        className,
      )}
    >
      {pulse && (
        <span className="relative flex size-1.5" aria-hidden="true">
          <span className={cn('absolute inline-flex size-full animate-ping rounded-full opacity-75', TONES[tone].bar)} />
          <span className={cn('relative inline-flex size-1.5 rounded-full', TONES[tone].bar)} />
        </span>
      )}
      {Icon && <Icon className={cn('size-3', spin && 'animate-spin')} aria-hidden="true" />}
      {children}
    </span>
  );
}
