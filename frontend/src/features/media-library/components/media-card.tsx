'use client';

import { AlertTriangle, Film, Image as ImageIcon, Loader2, Pencil, RotateCcw, Sparkles, Trash2, Wand2 } from 'lucide-react';
import { toast } from 'sonner';
import { ToneBadge } from '@/components/tone-badge';
import { Button } from '@/components/ui/button';
import { errorMessage } from '@/lib/api-client';
import { MoveToFolderMenu } from '@/features/folders/components/folders';
import { cn } from '@/lib/utils';
import { useDeleteMedia, useReprocessMedia } from '../api';
import { formatDuration, thumbnailOf, type MediaAsset } from '../types';

/** Square library tile. `selectable` turns it into a toggle (media picker) with no edit/delete actions. */
export function MediaCard({
  asset,
  onEdit,
  selectable,
  selected,
  onToggle,
  canOrganize,
}: {
  asset: MediaAsset;
  onEdit?: (asset: MediaAsset) => void;
  /** Shows the "Move to folder" menu (owners and editors). */
  canOrganize?: boolean;
  selectable?: boolean;
  selected?: boolean;
  onToggle?: (asset: MediaAsset) => void;
}) {
  const remove = useDeleteMedia();
  const reprocess = useReprocessMedia();
  const thumb = thumbnailOf(asset);
  const tags = [...asset.tags, ...asset.aiTags.filter((t) => !asset.tags.includes(t))];

  const onDelete = () => {
    if (!window.confirm(`Delete “${asset.title}” and free its storage? Videos already made with it keep working.`)) return;
    remove.mutate(asset.id, { onSuccess: () => toast.success('Deleted.'), onError: (e) => toast.error(errorMessage(e)) });
  };

  const media = (
    <div className="relative aspect-square overflow-hidden bg-muted">
      {thumb && asset.status !== 'Failed' ? (
        // eslint-disable-next-line @next/next/no-img-element -- our own media host
        <img src={thumb} alt={asset.title} className="size-full object-cover transition-transform group-hover:scale-[1.03]" loading="lazy" />
      ) : (
        <div className="flex size-full items-center justify-center text-muted-foreground">
          {asset.type === 'Video' ? <Film className="size-8" /> : <ImageIcon className="size-8" />}
        </div>
      )}
      <div className="absolute top-2 left-2 flex gap-1">
        {asset.type === 'Video' ? (
          <ToneBadge tone="violet" icon={Film} className="shadow-sm">
            {asset.durationSeconds ? formatDuration(asset.durationSeconds) : 'Video'}
          </ToneBadge>
        ) : (
          <ToneBadge tone="sky" icon={ImageIcon} className="shadow-sm">
            Photo
          </ToneBadge>
        )}
        {asset.isAiGenerated && (
          <ToneBadge tone="coral" icon={Wand2} className="shadow-sm">
            AI
          </ToneBadge>
        )}
      </div>
      {asset.status === 'Processing' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center gap-2 bg-black/45 text-white">
          <Loader2 className="size-6 animate-spin" />
          <span className="text-xs font-medium">Preparing and tagging…</span>
        </div>
      )}
      {asset.status === 'Failed' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center gap-2 bg-red-50 p-3 text-center text-red-800 dark:bg-red-950/60 dark:text-red-200">
          <AlertTriangle className="size-6" />
          <span className="line-clamp-3 text-xs">{asset.processingError ?? 'Processing failed.'}</span>
        </div>
      )}
      {selectable && (
        <span
          aria-hidden="true"
          className={cn(
            'absolute top-2 right-2 flex size-6 items-center justify-center rounded-full border-2 border-white text-xs font-bold text-white shadow',
            selected ? 'bg-sky-500' : 'bg-black/30',
          )}
        >
          {selected ? '✓' : ''}
        </span>
      )}
    </div>
  );

  if (selectable) {
    return (
      <button
        type="button"
        aria-pressed={selected}
        onClick={() => onToggle?.(asset)}
        className={cn(
          'group overflow-hidden rounded-xl border bg-card text-left transition-shadow focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:outline-none',
          selected && 'ring-2 ring-sky-500',
        )}
      >
        {media}
        <p className="truncate px-2 py-1.5 text-xs font-medium">{asset.title}</p>
      </button>
    );
  }

  return (
    <article className="group w-full overflow-hidden rounded-2xl border bg-card transition-shadow hover:shadow-md">
      {media}
      <div className="space-y-2 p-3">
        <p className="truncate text-sm font-medium" title={asset.title}>
          {asset.title}
        </p>
        {tags.length > 0 ? (
          <div className="flex max-h-12 flex-wrap gap-1 overflow-hidden">
            {tags.slice(0, 6).map((tag) => (
              <ToneBadge key={tag} tone={asset.tags.includes(tag) ? 'teal' : 'sky'} icon={asset.tags.includes(tag) ? undefined : Sparkles} className="h-5">
                {tag}
              </ToneBadge>
            ))}
          </div>
        ) : (
          <p className="text-xs text-muted-foreground">{asset.status === 'Processing' ? 'Tags on the way…' : 'No tags yet'}</p>
        )}
        <div className="flex items-center gap-1">
          {asset.status === 'Failed' ? (
            <Button
              variant="soft"
              size="sm"
              disabled={reprocess.isPending}
              onClick={() => reprocess.mutate(asset.id, { onError: (e) => toast.error(errorMessage(e)) })}
            >
              <RotateCcw className="size-3.5" /> Try again
            </Button>
          ) : (
            <Button variant="soft" size="sm" disabled={asset.status === 'Processing'} onClick={() => onEdit?.(asset)}>
              <Pencil className="size-3.5" /> Edit
            </Button>
          )}
          {canOrganize && <MoveToFolderMenu section="Media" itemId={asset.id} folderId={asset.folderId} className="ml-auto text-muted-foreground" />}
          <Button variant="ghost" size="icon-sm" aria-label={`Delete ${asset.title}`} className={cn('text-muted-foreground hover:text-destructive', !canOrganize && 'ml-auto')} disabled={remove.isPending} onClick={onDelete}>
            <Trash2 className="size-4" />
          </Button>
        </div>
      </div>
    </article>
  );
}
