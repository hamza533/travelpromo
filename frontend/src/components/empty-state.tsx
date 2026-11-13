import type { LucideIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';
import { TONES, type Tone } from '@/lib/tones';

/** Invitation shown where a list is empty: a tinted icon "illustration", a headline, one line, an action. */
export function EmptyState({
  icon: Icon,
  tone,
  title,
  description,
  action,
  className,
}: {
  icon: LucideIcon;
  tone: Tone;
  title: string;
  description?: ReactNode;
  action?: ReactNode;
  className?: string;
}) {
  return (
    <div className={cn('flex flex-col items-center gap-4 rounded-2xl border border-dashed bg-card px-6 py-14 text-center', className)}>
      <div className="relative" aria-hidden="true">
        <span className={cn('absolute -inset-3 rounded-full opacity-40 blur-xl', TONES[tone].bar)} />
        <span className={cn('relative flex size-16 items-center justify-center rounded-2xl', TONES[tone].soft)}>
          <Icon className="size-8" />
        </span>
      </div>
      <div className="max-w-md space-y-1">
        <p className="text-base font-semibold">{title}</p>
        {description && <p className="text-sm text-muted-foreground">{description}</p>}
      </div>
      {action}
    </div>
  );
}
