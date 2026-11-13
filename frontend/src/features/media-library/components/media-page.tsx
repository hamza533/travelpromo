'use client';

import { CheckCircle2, CloudUpload, Film, Image as ImageIcon, Images, Layers, Music, Search, Sparkles, Upload, XCircle } from 'lucide-react';
import { useSearchParams } from 'next/navigation';
import { useCallback, useDeferredValue, useRef, useState, type DragEvent } from 'react';
import { EmptyState } from '@/components/empty-state';
import { PageHeader } from '@/components/page-header';
import { formatBytes, StorageMeter } from '@/components/storage-meter';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage, isStorageFull } from '@/lib/api-client';
import { TONES, type Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { useSettings } from '@/features/settings/api';
import { MusicLibrary } from '@/features/music/components/music-library';
import { DraggableItem, FolderBar, FolderDnd, useFolderFilter } from '@/features/folders/components/folders';
import { usePermissions } from '@/features/team/api';
import { useMedia, useMediaTags, useUploadMedia } from '../api';
import { ACCEPTED_MEDIA, MAX_PHOTO_BYTES, MAX_VIDEO_BYTES, type MediaAsset, type MediaAssetType } from '../types';
import { MediaCard } from './media-card';
import { MediaEditDialog } from './media-edit-dialog';

type QueueItem = { key: string; file: File; progress: number; state: 'waiting' | 'uploading' | 'done' | 'error'; error?: string };

const TYPE_FILTERS: { value: MediaAssetType | 'All'; label: string; icon: typeof Layers; tone: Tone }[] = [
  { value: 'All', label: 'All media', icon: Layers, tone: 'teal' },
  { value: 'Photo', label: 'Photos', icon: ImageIcon, tone: 'sky' },
  { value: 'Video', label: 'Videos', icon: Film, tone: 'violet' },
];

function precheck(file: File): string | null {
  const isVideo = file.type.startsWith('video/');
  const isImage = file.type.startsWith('image/');
  if (!isVideo && !isImage) return 'Not a photo or video.';
  const max = isVideo ? MAX_VIDEO_BYTES : MAX_PHOTO_BYTES;
  return file.size > max ? `Too large (max ${formatBytes(max)}).` : null;
}

export type MediaTab = 'media' | 'music';

/** Photos & clips (processed, tagged, matched to scenes) and the agency's own music for Reels. */
export function MediaPage() {
  // ?tab=music opens the Music tab (linked from the campaign builder); the page wraps this in Suspense.
  const [tab, setTab] = useState<MediaTab>(useSearchParams().get('tab') === 'music' ? 'music' : 'media');
  const [folder, setFolder] = useFolderFilter();
  const [type, setType] = useState<MediaAssetType | 'All'>('All');
  const [search, setSearch] = useState('');
  const [tag, setTag] = useState<string | null>(null);
  const deferredSearch = useDeferredValue(search.trim());
  const media = useMedia({ type: type === 'All' ? undefined : type, search: deferredSearch || undefined, tag: tag ?? undefined, folder });
  const tags = useMediaTags();
  const storage = useSettings().data?.storage;
  const [editing, setEditing] = useState<MediaAsset | null>(null);

  const upload = useUploadMedia();
  const { canEdit } = usePermissions();
  const [queue, setQueue] = useState<QueueItem[]>([]);
  const running = useRef(false);
  const inputRef = useRef<HTMLInputElement>(null);
  const [dragOver, setDragOver] = useState(false);

  const patch = (key: string, change: Partial<QueueItem>) => setQueue((q) => q.map((i) => (i.key === key ? { ...i, ...change } : i)));

  // One upload at a time: keeps bandwidth for the progress bar and the renderer's queue short.
  const pump = useCallback(
    async (items: QueueItem[]) => {
      if (running.current) return;
      running.current = true;
      for (const item of items) {
        patch(item.key, { state: 'uploading' });
        try {
          await upload.mutateAsync({ file: item.file, onProgress: (p) => patch(item.key, { progress: p }) });
          patch(item.key, { state: 'done', progress: 1 });
        } catch (e) {
          patch(item.key, { state: 'error', error: isStorageFull(e) ? 'Storage is full.' : errorMessage(e) });
        }
      }
      running.current = false;
    },
    [upload],
  );

  const addFiles = (files: FileList | File[]) => {
    const items: QueueItem[] = [...files].map((file) => {
      const problem = precheck(file);
      return { key: `${file.name}-${file.size}-${crypto.randomUUID()}`, file, progress: 0, state: problem ? 'error' : 'waiting', error: problem ?? undefined };
    });
    setQueue((q) => [...items, ...q.filter((i) => i.state !== 'done')].slice(0, 30));
    void pump(items.filter((i) => i.state === 'waiting'));
  };

  const onDrop = (e: DragEvent) => {
    e.preventDefault();
    setDragOver(false);
    if (canEdit && tab === 'media' && e.dataTransfer.files.length) addFiles(e.dataTransfer.files);
  };

  const filtered = search || tag || type !== 'All' || folder;

  return (
    <div
      onDragOver={(e) => {
        if (e.dataTransfer.types.includes('Files')) {
          e.preventDefault();
          setDragOver(true);
        }
      }}
      onDragLeave={(e) => e.currentTarget === e.target && setDragOver(false)}
      onDrop={onDrop}
    >
      <PageHeader
        title="Media"
        description="Your own photos and clips. AI suggests tags so videos can pick the right shot for each scene."
        icon={Images}
        tone="sky"
        actions={
          canEdit && tab === 'media' && (
            <Button size="lg" className="bg-sky-600 text-white hover:bg-sky-700" onClick={() => inputRef.current?.click()}>
              <Upload className="size-4" /> Upload
            </Button>
          )
        }
      />
      <input
        ref={inputRef}
        type="file"
        accept={ACCEPTED_MEDIA}
        multiple
        hidden
        onChange={(e) => {
          if (e.target.files?.length) addFiles(e.target.files);
          e.target.value = '';
        }}
      />

      <MediaTabs tab={tab} onChange={setTab} />

      {tab === 'music' ? (
        <MusicLibrary />
      ) : (
      <>
      <div className="mb-6 grid gap-4 lg:grid-cols-[1fr_20rem]">
        {canEdit ? (
        <button
          type="button"
          onClick={() => inputRef.current?.click()}
          className={cn(
            'flex items-center gap-4 rounded-2xl border-2 border-dashed p-5 text-left transition-colors hover:border-sky-400 hover:bg-sky-50/50 dark:hover:bg-sky-400/5',
            dragOver && 'border-sky-500 bg-sky-50 dark:bg-sky-400/10',
          )}
        >
          <span className="flex size-12 shrink-0 items-center justify-center rounded-2xl bg-sky-100 text-sky-700 dark:bg-sky-400/15 dark:text-sky-300">
            <CloudUpload className="size-6" />
          </span>
          <span>
            <span className="block font-medium">{dragOver ? 'Drop to upload' : 'Drag photos and videos here, or click to choose'}</span>
            <span className="block text-sm text-muted-foreground">
              JPEG, PNG, WebP up to 20 MB · MP4, MOV, WebM up to 500 MB (videos are trimmed to 60 s)
            </span>
          </span>
        </button>
        ) : (
          <p className="rounded-2xl border border-dashed p-5 text-sm text-muted-foreground">Only owners and editors can upload or change media.</p>
        )}
        {storage && (
          <div className="rounded-2xl border bg-card px-4 py-3">
            <StorageMeter usedBytes={storage.usedBytes} quotaBytes={storage.quotaBytes} />
          </div>
        )}
      </div>

      {queue.length > 0 && (
        <section aria-label="Uploads" className="mb-6 space-y-2 rounded-2xl border bg-card p-3">
          {queue.map((item) => (
            <div key={item.key} className="flex items-center gap-3 text-sm">
              {item.state === 'done' ? (
                <CheckCircle2 className="size-4 shrink-0 text-emerald-500" />
              ) : item.state === 'error' ? (
                <XCircle className="size-4 shrink-0 text-red-500" />
              ) : (
                <CloudUpload className="size-4 shrink-0 animate-pulse text-sky-500" />
              )}
              <span className="w-48 truncate" title={item.file.name}>
                {item.file.name}
              </span>
              {item.state === 'error' ? (
                <span className="flex-1 truncate text-red-600 dark:text-red-400">{item.error}</span>
              ) : (
                <div className="h-1.5 flex-1 overflow-hidden rounded-full bg-muted" role="progressbar" aria-valuenow={Math.round(item.progress * 100)} aria-valuemin={0} aria-valuemax={100} aria-label={`Uploading ${item.file.name}`}>
                  <div className={cn('h-full rounded-full transition-[width]', item.state === 'done' ? 'bg-emerald-500' : 'bg-sky-500')} style={{ width: `${Math.round(item.progress * 100)}%` }} />
                </div>
              )}
              <span className="w-16 text-right text-xs text-muted-foreground tabular-nums">
                {item.state === 'done' ? 'Done' : item.state === 'waiting' ? 'Waiting' : item.state === 'error' ? '' : `${Math.round(item.progress * 100)}%`}
              </span>
            </div>
          ))}
          {queue.every((i) => i.state === 'done' || i.state === 'error') && (
            <div className="flex justify-end">
              <Button variant="ghost" size="sm" onClick={() => setQueue([])}>
                Clear
              </Button>
            </div>
          )}
        </section>
      )}

      <FolderDnd section="Media" enabled={canEdit}>
      <FolderBar section="Media" value={folder} onChange={setFolder} canEdit={canEdit} />

      <div className="mb-4 flex flex-wrap items-center gap-2">
        {TYPE_FILTERS.map((f) => {
          const Icon = f.icon;
          const selected = type === f.value;
          return (
            <button
              key={f.value}
              type="button"
              aria-pressed={selected}
              onClick={() => setType(f.value)}
              className={cn('inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-sm font-medium', selected ? TONES[f.tone].solid : TONES[f.tone].soft)}
            >
              <Icon className="size-3.5" /> {f.label}
            </button>
          );
        })}
        <div className="relative ml-auto w-full max-w-xs">
          <Search className="absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
          <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Search titles, tags, descriptions" aria-label="Search media" className="pl-9" />
        </div>
      </div>

      {!!tags.data?.length && (
        <div className="mb-6 flex flex-wrap gap-1.5" role="group" aria-label="Filter by tag">
          {tags.data.map(({ tag: t, count }) => (
            <button
              key={t}
              type="button"
              aria-pressed={tag === t}
              onClick={() => setTag(tag === t ? null : t)}
              className={cn(
                'inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-medium',
                tag === t ? 'bg-teal-600 text-white' : 'bg-muted text-muted-foreground hover:bg-teal-100 hover:text-teal-800 dark:hover:bg-teal-400/15 dark:hover:text-teal-300',
              )}
            >
              #{t} <span className="opacity-70">{count}</span>
            </button>
          ))}
        </div>
      )}

      {media.isPending && (
        <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-5">
          {Array.from({ length: 5 }, (_, i) => (
            <Skeleton key={i} className="aspect-[3/4] rounded-2xl" />
          ))}
        </div>
      )}
      {media.isError && (
        <Alert variant="destructive">
          <AlertDescription>{errorMessage(media.error)}</AlertDescription>
        </Alert>
      )}
      {media.data?.length === 0 && (
        <EmptyState
          icon={filtered ? Search : Images}
          tone="sky"
          title={filtered ? 'Nothing matches these filters' : 'Upload your first photos and clips'}
          description={
            filtered ? 'Try another tag or search term.' : (
              <>
                Your own footage makes promos feel authentic. Pick <strong>My media</strong> or <strong>Blend</strong> when you create a campaign.
              </>
            )
          }
          action={
            !filtered && (
              <Button className="bg-sky-600 text-white hover:bg-sky-700" onClick={() => inputRef.current?.click()}>
                <Upload className="size-4" /> Upload
              </Button>
            )
          }
        />
      )}
      {!!media.data?.length && (
        <>
          <p className="mb-3 flex items-center gap-1.5 text-xs text-muted-foreground">
            <Sparkles className="size-3.5 text-sky-500" aria-hidden="true" /> Sparkle tags were suggested by AI; teal ones are yours.
          </p>
          <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5">
            {media.data.map((asset) => (
              <DraggableItem key={asset.id} id={asset.id} label={asset.title} folderId={asset.folderId} enabled={canEdit} className="flex">
                <MediaCard asset={asset} onEdit={setEditing} canOrganize={canEdit} />
              </DraggableItem>
            ))}
          </div>
        </>
      )}

      </FolderDnd>
      </>
      )}

      <MediaEditDialog asset={editing} onClose={() => setEditing(null)} />
    </div>
  );
}

function MediaTabs({ tab, onChange }: { tab: MediaTab; onChange: (tab: MediaTab) => void }) {
  return (
    <div role="tablist" aria-label="Media view" className="mb-6 inline-flex rounded-xl bg-muted p-1">
      {(['media', 'music'] as const).map((t) => {
        const Icon = t === 'media' ? Images : Music;
        return (
          <button
            key={t}
            role="tab"
            type="button"
            aria-selected={tab === t}
            onClick={() => onChange(t)}
            className={cn('inline-flex items-center gap-1.5 rounded-lg px-4 py-1.5 text-sm text-muted-foreground', tab === t && 'bg-card font-medium text-foreground shadow-xs')}
          >
            <Icon className={cn('size-4', tab === t && (t === 'media' ? 'text-sky-500' : 'text-violet-500'))} />
            {t === 'media' ? 'Photos & clips' : 'Music'}
          </button>
        );
      })}
    </div>
  );
}
