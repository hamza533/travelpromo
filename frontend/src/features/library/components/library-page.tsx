'use client';

import { CalendarClock, FolderOpen, LayoutGrid, Layers, Sparkles } from 'lucide-react';
import Link from 'next/link';
import { useState } from 'react';
import { EmptyState } from '@/components/empty-state';
import { PageHeader } from '@/components/page-header';
import { StorageMeter } from '@/components/storage-meter';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { buttonVariants } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import { TONES } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { FORMAT_STYLE } from './post-badges';
import { useSettings } from '@/features/settings/api';
import { DraggableItem, FolderBar, FolderDnd, useFolderFilter } from '@/features/folders/components/folders';
import { usePermissions } from '@/features/team/api';
import { usePosts } from '../api';
import { FORMAT_LABELS, type PostFormat } from '../types';
import { PostCard } from './post-card';
import { ScheduleList } from './schedule-list';

const FORMATS: (PostFormat | 'All')[] = ['All', 'Reel', 'ImagePost', 'Carousel', 'Story'];

export function LibraryPage() {
  const [tab, setTab] = useState<'posts' | 'schedule'>('posts');
  const [format, setFormat] = useState<PostFormat | 'All'>('All');
  const [folder, setFolder] = useFolderFilter();
  const { canEdit } = usePermissions();
  const posts = usePosts({ status: 'Saved', format: format === 'All' ? undefined : format, folder });
  const storage = useSettings().data?.storage;

  return (
    <>
      <PageHeader
        title="Library"
        description="Saved posts, ready to publish or schedule whenever you like."
        icon={FolderOpen}
        tone="amber"
        actions={
          <Link href="/create/new" className={buttonVariants({ variant: 'ai' })}>
            <Sparkles className="size-4" /> Create content
          </Link>
        }
      />

      <div className="mb-6 flex flex-wrap items-center justify-between gap-4">
        <div role="tablist" aria-label="Library view" className="inline-flex rounded-xl bg-muted p-1">
          {(['posts', 'schedule'] as const).map((t) => {
            const Icon = t === 'posts' ? LayoutGrid : CalendarClock;
            return (
              <button
                key={t}
                role="tab"
                type="button"
                aria-selected={tab === t}
                onClick={() => setTab(t)}
                className={cn(
                  'inline-flex items-center gap-1.5 rounded-lg px-4 py-1.5 text-sm text-muted-foreground',
                  tab === t && 'bg-card font-medium text-foreground shadow-xs',
                )}
              >
                <Icon className={cn('size-4', tab === t && (t === 'posts' ? 'text-amber-500' : 'text-sky-500'))} />
                {t === 'posts' ? 'Posts' : 'Schedule'}
              </button>
            );
          })}
        </div>
        {storage && (
          <div className="w-full max-w-xs rounded-2xl border bg-card px-4 py-3">
            <StorageMeter usedBytes={storage.usedBytes} quotaBytes={storage.quotaBytes} />
          </div>
        )}
      </div>

      {tab === 'schedule' ? (
        <ScheduleList />
      ) : (
        <FolderDnd section="Posts" enabled={canEdit}>
          <FolderBar section="Posts" value={folder} onChange={setFolder} canEdit={canEdit} />
        <>
          <div className="mb-4 flex flex-wrap gap-2" role="group" aria-label="Filter by format">
            {FORMATS.map((f) => {
              const style = f === 'All' ? { tone: 'teal' as const, icon: Layers } : FORMAT_STYLE[f];
              const Icon = style.icon;
              const selected = format === f;
              return (
                <button
                  key={f}
                  type="button"
                  aria-pressed={selected}
                  onClick={() => setFormat(f)}
                  className={cn(
                    'inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-sm font-medium transition-colors',
                    selected ? TONES[style.tone].solid : TONES[style.tone].soft,
                  )}
                >
                  <Icon className="size-3.5" />
                  {f === 'All' ? 'All formats' : FORMAT_LABELS[f]}
                </button>
              );
            })}
          </div>

          {posts.isPending && (
            <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-5">
              {Array.from({ length: 5 }, (_, i) => (
                <Skeleton key={i} className="aspect-[9/16] w-full" />
              ))}
            </div>
          )}
          {posts.isError && (
            <Alert variant="destructive">
              <AlertDescription>{errorMessage(posts.error)}</AlertDescription>
            </Alert>
          )}
          {posts.data?.length === 0 && (
            <EmptyState
              icon={FolderOpen}
              tone="amber"
              title={folder ? 'No saved posts here yet' : format === 'All' ? 'Your library is ready for posts' : `No saved ${FORMAT_LABELS[format].toLowerCase()}s yet`}
              description="Generate content from a tour, then save the drafts you like in the studio. Saved posts stay here until you delete them."
              action={
                <Link href="/create/new" className={buttonVariants({ variant: 'ai' })}>
                  <Sparkles className="size-4" /> Create content
                </Link>
              }
            />
          )}
          {!!posts.data?.length && (
            <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-5">
              {posts.data.map((post) => (
                <DraggableItem key={post.id} id={post.id} label={post.headline} folderId={post.folderId} enabled={canEdit} className="flex">
                  <PostCard post={post} canOrganize={canEdit} />
                </DraggableItem>
              ))}
            </div>
          )}
        </>
        </FolderDnd>
      )}
    </>
  );
}
