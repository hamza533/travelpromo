import { cn } from '@/lib/utils';

/** AI score as a small ring: green at 85+, amber at 70–84, gray below. */
export function ScoreRing({ score, size = 40, className, title }: { score: number; size?: number; className?: string; title?: string }) {
  const value = Math.max(0, Math.min(100, Math.round(score)));
  const stroke = 4;
  const r = (size - stroke) / 2;
  const circumference = 2 * Math.PI * r;
  const tone = value >= 85 ? 'text-emerald-500' : value >= 70 ? 'text-amber-500' : 'text-muted-foreground';

  return (
    <span
      role="img"
      aria-label={`AI score ${value} out of 100`}
      title={title}
      className={cn('relative inline-flex shrink-0 items-center justify-center', className)}
      style={{ width: size, height: size }}
    >
      <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} className="-rotate-90" aria-hidden="true">
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" strokeWidth={stroke} className="stroke-muted" />
        <circle
          cx={size / 2}
          cy={size / 2}
          r={r}
          fill="none"
          strokeWidth={stroke}
          strokeLinecap="round"
          stroke="currentColor"
          strokeDasharray={circumference}
          strokeDashoffset={circumference * (1 - value / 100)}
          className={cn('transition-[stroke-dashoffset]', tone)}
        />
      </svg>
      <span className="absolute text-xs font-semibold tabular-nums">{value}</span>
    </span>
  );
}
