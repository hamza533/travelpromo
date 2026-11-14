'use client';

import { Check, Clapperboard, Image as ImageIcon, Shuffle, type LucideIcon } from 'lucide-react';
import { IconTile } from '@/components/ui/icon-tile';
import { TONES, type Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { Pane } from '@/features/studio/components/studio-panes';
import type { ReelStyle } from '../types';

export const REEL_STYLES: { style: ReelStyle; label: string; hint: string; icon: LucideIcon; tone: Tone }[] = [
  { style: 'Videos', label: 'Video clips', hint: 'Moving footage for each stop of the trip', icon: Clapperboard, tone: 'violet' },
  { style: 'BestMatch', label: 'Best match', hint: 'Clip or photo, whichever fits each stop best', icon: Shuffle, tone: 'sky' },
  { style: 'Photos', label: 'Photos', hint: 'A photo slideshow with slow zoom', icon: ImageIcon, tone: 'amber' },
];

/** What the Reels are built from, stop by stop along the itinerary. Read-only without onChange. */
export function ReelStylePane({ value, onChange }: { value: ReelStyle; onChange?: (style: ReelStyle) => void }) {
  const interactive = !!onChange;
  return (
    <Pane title="Reel footage" icon={Clapperboard} tone="violet">
      <div className="space-y-2" role="radiogroup" aria-label="Reel footage">
        {REEL_STYLES.filter((s) => interactive || s.style === value).map((s) => {
          const selected = s.style === value;
          return (
            <button
              key={s.style}
              type="button"
              role="radio"
              aria-checked={selected}
              disabled={!interactive}
              onClick={() => onChange?.(s.style)}
              className={cn(
                'flex w-full items-center gap-2.5 rounded-xl border p-2 text-left text-sm transition-colors disabled:cursor-default',
                interactive && 'hover:bg-muted',
                selected && cn('border-transparent ring-2', TONES[s.tone].ring),
              )}
            >
              <IconTile icon={s.icon} tone={s.tone} size="sm" solid={selected} />
              <span className="min-w-0 flex-1">
                <span className="block leading-tight font-medium">{s.label}</span>
                <span className="block truncate text-xs text-muted-foreground">{s.hint}</span>
              </span>
              {selected && <Check className={cn('size-4', TONES[s.tone].text)} aria-hidden="true" />}
            </button>
          );
        })}
      </div>
      {interactive && value === 'Videos' && (
        <p className="mt-2 text-xs text-muted-foreground">A stop without a fitting clip shows a matching photo instead.</p>
      )}
    </Pane>
  );
}
