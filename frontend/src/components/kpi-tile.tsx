import { ArrowDownRight, ArrowUpRight, type LucideIcon } from 'lucide-react';
import { IconTile } from '@/components/ui/icon-tile';
import type { Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';

/**
 * A headline number with its tinted icon. `change` (a fraction, 0.12 = +12%) adds a colored
 * arrow versus the previous period; `null` means there's nothing to compare with.
 */
export function KpiTile({
  icon,
  tone,
  label,
  value,
  hint,
  change,
}: {
  icon: LucideIcon;
  tone: Tone;
  label: string;
  value: number | string;
  hint?: string;
  change?: number | null;
}) {
  return (
    <div className="flex items-center gap-3 rounded-2xl border bg-card p-4">
      <IconTile icon={icon} tone={tone} size="lg" />
      <div className="min-w-0">
        <p className="flex items-baseline gap-2 text-2xl leading-tight font-semibold tabular-nums">
          {value}
          {change !== undefined && change !== null && Number.isFinite(change) && <Change value={change} />}
        </p>
        <p className="truncate text-xs text-muted-foreground" title={hint}>
          {label}
        </p>
      </div>
    </div>
  );
}

function Change({ value }: { value: number }) {
  const up = value >= 0;
  const Icon = up ? ArrowUpRight : ArrowDownRight;
  return (
    <span
      className={cn(
        'inline-flex items-center text-xs font-medium',
        up ? 'text-emerald-600 dark:text-emerald-400' : 'text-red-600 dark:text-red-400',
      )}
      title="Compared with the previous period"
    >
      <Icon className="size-3.5" aria-hidden="true" />
      {Math.abs(value * 100).toFixed(0)}%
    </span>
  );
}
