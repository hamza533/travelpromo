import { HardDrive } from 'lucide-react';
import { cn } from '@/lib/utils';

export function formatBytes(bytes: number): string {
  if (bytes >= 1024 ** 3) return `${(bytes / 1024 ** 3).toFixed(bytes >= 10 * 1024 ** 3 ? 0 : 1)} GB`;
  if (bytes >= 1024 ** 2) return `${(bytes / 1024 ** 2).toFixed(bytes >= 10 * 1024 ** 2 ? 0 : 1)} MB`;
  if (bytes >= 1024) return `${Math.round(bytes / 1024)} KB`;
  return `${bytes} B`;
}

/** Used/total bar; turns amber at 80% and red when new creations are blocked. */
export function StorageMeter({ usedBytes, quotaBytes, className }: { usedBytes: number; quotaBytes: number; className?: string }) {
  const ratio = quotaBytes > 0 ? Math.min(1, usedBytes / quotaBytes) : 1;
  const percent = Math.round(ratio * 100);
  const tone = ratio >= 1 ? 'bg-destructive' : ratio >= 0.8 ? 'bg-amber-500' : 'bg-primary';

  return (
    <div className={cn('space-y-2', className)}>
      <div className="flex items-center justify-between gap-4 text-sm">
        <span className="flex items-center gap-2 font-medium">
          <HardDrive className="size-4 text-muted-foreground" /> Storage
        </span>
        <span className="text-muted-foreground tabular-nums">
          {formatBytes(usedBytes)} of {formatBytes(quotaBytes)} used
        </span>
      </div>
      <div
        role="meter"
        aria-label="Storage used"
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={percent}
        className="h-2 overflow-hidden rounded-full bg-muted"
      >
        <div className={cn('h-full rounded-full transition-[width]', tone)} style={{ width: `${Math.max(percent, usedBytes > 0 ? 1 : 0)}%` }} />
      </div>
      {ratio >= 1 && (
        <p className="text-sm text-destructive">Storage is full — new posts can’t be created until you delete some.</p>
      )}
    </div>
  );
}
