'use client';

import {
  DndContext,
  DragOverlay,
  PointerSensor,
  KeyboardSensor,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
  type DragEndEvent,
  type DragStartEvent,
} from '@dnd-kit/core';
import { CalendarCheck2, CalendarDays, CheckCircle2, ChevronLeft, ChevronRight, FolderOpen, GripVertical, HardDrive, Sparkles, Users } from 'lucide-react';
import Link from 'next/link';
import { useMemo, useState } from 'react';
import { toast } from 'sonner';
import { EmptyState } from '@/components/empty-state';
import { KpiTile } from '@/components/kpi-tile';
import { PageHeader } from '@/components/page-header';
import { formatBytes } from '@/components/storage-meter';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { IconTile } from '@/components/ui/icon-tile';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import { defaultScheduleValue, toLocalInputValue } from '@/lib/time-zone';
import { TONES, type Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { formatCount, usePublicationReach } from '@/features/analytics/api';
import { usePosts, usePublications, useReschedulePublication } from '@/features/library/api';
import { FormatBadge, FORMAT_STYLE } from '@/features/library/components/post-badges';
import { PublishDialog } from '@/features/library/components/publish-dialog';
import { PUBLICATION_STYLE } from '@/features/library/components/publication-status-badge';
import type { Post, Publication } from '@/features/library/types';
import { useSettings } from '@/features/settings/api';
import { usePermissions } from '@/features/team/api';
import { addDays, addMonths, formatDay, formatTime, monthDays, sameMonth, weekDays, type DayKey } from '../dates';

type View = 'month' | 'week';
type Entry = { publication: Publication; post: Post | undefined; day: DayKey; time: string };

export function CalendarPage() {
  const settings = useSettings();
  const posts = usePosts({ status: 'Saved' });
  const publications = usePublications();
  const reschedule = useReschedulePublication();
  const timeZone = settings.data?.preferences.timeZone;

  if (!timeZone || posts.isPending || publications.isPending) {
    // Also keeps the clock out of the prerendered shell: "today" is only read once data exists.
    return (
      <>
        <PageHeader title="Calendar" description="Plan what goes out, and when." icon={CalendarDays} tone="teal" />
        <div className="grid gap-4 sm:grid-cols-4">
          {Array.from({ length: 4 }, (_, i) => (
            <Skeleton key={i} className="h-20" />
          ))}
        </div>
        <Skeleton className="mt-6 h-[32rem] w-full" />
      </>
    );
  }

  if (posts.isError || publications.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(posts.error ?? publications.error)}</AlertDescription>
      </Alert>
    );
  }

  return (
    <Planner
      timeZone={timeZone}
      posts={posts.data}
      publications={publications.data}
      storage={settings.data?.storage}
      onReschedule={(id, scheduledForLocal) =>
        reschedule.mutate(
          { id, scheduledForLocal },
          { onSuccess: () => toast.success('Moved.'), onError: (e) => toast.error(errorMessage(e)) },
        )
      }
    />
  );
}

function Planner({
  timeZone,
  posts,
  publications,
  storage,
  onReschedule,
}: {
  timeZone: string;
  posts: Post[];
  publications: Publication[];
  storage?: { usedBytes: number; quotaBytes: number };
  onReschedule: (publicationId: string, scheduledForLocal: string) => void;
}) {
  const { canPublish } = usePermissions();
  const [nowLocal] = useState(() => toLocalInputValue(new Date(), timeZone));
  const today = nowLocal.slice(0, 10);
  const [view, setView] = useState<View>('month');
  const [anchor, setAnchor] = useState<DayKey>(today);
  const [dragging, setDragging] = useState<{ kind: 'post'; post: Post } | { kind: 'publication'; entry: Entry } | null>(null);
  const [scheduling, setScheduling] = useState<{ post: Post; at: string } | null>(null);

  const postsById = useMemo(() => new Map(posts.map((p) => [p.id, p])), [posts]);
  const entriesByDay = useMemo(() => {
    const map = new Map<DayKey, Entry[]>();
    for (const publication of publications) {
      if (publication.status === 'Cancelled') continue;
      const local = toLocalInputValue(new Date(publication.scheduledForUtc), timeZone);
      const entry = { publication, post: postsById.get(publication.postId), day: local.slice(0, 10), time: local.slice(11) };
      map.set(entry.day, [...(map.get(entry.day) ?? []), entry]);
    }
    for (const list of map.values()) list.sort((a, b) => a.time.localeCompare(b.time));
    return map;
  }, [publications, postsById, timeZone]);

  const days = view === 'month' ? monthDays(anchor) : weekDays(anchor);
  const weekEnd = addDays(today, 7);
  const scheduledThisWeek = publications.filter((p) => p.status === 'Scheduled' && toLocalInputValue(new Date(p.scheduledForUtc), timeZone).slice(0, 10) < weekEnd).length;
  const published = publications.filter((p) => p.status === 'Published' || p.status === 'PartiallyPublished').length;
  const unscheduled = posts.filter((p) => !p.publications.some((pub) => pub.status === 'Scheduled' || pub.status === 'Publishing'));

  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 6 } }), useSensor(KeyboardSensor));

  const onDragStart = ({ active }: DragStartEvent) => {
    const data = active.data.current as { post?: Post; entry?: Entry } | undefined;
    if (data?.post) setDragging({ kind: 'post', post: data.post });
    else if (data?.entry) setDragging({ kind: 'publication', entry: data.entry });
  };

  const onDragEnd = ({ active, over }: DragEndEvent) => {
    setDragging(null);
    const day = over?.data.current?.day as DayKey | undefined;
    if (!day) return;
    if (!canPublish) {
      toast.error('Your role can’t schedule posts. Ask an owner or editor.');
      return;
    }
    const data = active.data.current as { post?: Post; entry?: Entry };

    if (data.entry) {
      if (data.entry.day === day) return;
      onReschedule(data.entry.publication.id, `${day}T${data.entry.time}`);
    } else if (data.post) {
      // Morning slot by default; today after 9:00 falls back to the next free quarter hour.
      const morning = `${day}T09:00`;
      setScheduling({ post: data.post, at: morning > nowLocal ? morning : defaultScheduleValue(timeZone) });
    }
  };

  const title =
    view === 'month'
      ? formatDay(anchor, { month: 'long', year: 'numeric' })
      : `${formatDay(days[0], { month: 'short', day: 'numeric' })} – ${formatDay(days[6], { month: 'short', day: 'numeric', year: 'numeric' })}`;

  return (
    <>
      <PageHeader
        title="Calendar"
        description={`Plan what goes out, and when. Times are in ${timeZone.replaceAll('_', ' ')}.`}
        icon={CalendarDays}
        tone="teal"
        actions={
          <Link href="/create/new" className={buttonVariants({ variant: 'ai' })}>
            <Sparkles className="size-4" /> Create content
          </Link>
        }
      />

      <div className="mb-6 grid grid-cols-2 gap-3 lg:grid-cols-4">
        <KpiTile icon={CalendarCheck2} tone="sky" label="Scheduled, next 7 days" value={scheduledThisWeek} />
        <KpiTile icon={CheckCircle2} tone="emerald" label="Published" value={published} />
        <KpiTile icon={FolderOpen} tone="amber" label="Ready to schedule" value={unscheduled.length} />
        <KpiTile
          icon={HardDrive}
          tone="violet"
          label="Storage used"
          value={storage ? `${Math.round((storage.usedBytes / Math.max(storage.quotaBytes, 1)) * 100)}%` : '—'}
          hint={storage ? `${formatBytes(storage.usedBytes)} of ${formatBytes(storage.quotaBytes)}` : undefined}
        />
      </div>

      <DndContext sensors={sensors} onDragStart={onDragStart} onDragEnd={onDragEnd} onDragCancel={() => setDragging(null)}>
        <div className="grid gap-6 xl:grid-cols-[1fr_17rem]">
          <section className="overflow-hidden rounded-2xl border bg-card" aria-label="Schedule">
            <div className="flex flex-wrap items-center justify-between gap-3 border-b px-4 py-3">
              <div className="flex items-center gap-1">
                <Button variant="ghost" size="icon-sm" aria-label="Previous" onClick={() => setAnchor((a) => (view === 'month' ? addMonths(a, -1) : addDays(a, -7)))}>
                  <ChevronLeft className="size-4" />
                </Button>
                <Button variant="ghost" size="icon-sm" aria-label="Next" onClick={() => setAnchor((a) => (view === 'month' ? addMonths(a, 1) : addDays(a, 7)))}>
                  <ChevronRight className="size-4" />
                </Button>
                <h2 className="ml-2 text-base font-semibold">{title}</h2>
                <Button variant="soft" size="sm" className="ml-2" onClick={() => setAnchor(today)}>
                  Today
                </Button>
              </div>
              <div role="tablist" aria-label="Calendar view" className="inline-flex rounded-lg bg-muted p-0.5">
                {(['month', 'week'] as const).map((v) => (
                  <button
                    key={v}
                    role="tab"
                    type="button"
                    aria-selected={view === v}
                    onClick={() => setView(v)}
                    className={cn('rounded-md px-3 py-1 text-sm text-muted-foreground capitalize', view === v && 'bg-card font-medium text-foreground shadow-xs')}
                  >
                    {v}
                  </button>
                ))}
              </div>
            </div>

            <div className="grid grid-cols-7 border-b bg-muted/40 text-center text-xs font-medium text-muted-foreground">
              {days.slice(0, 7).map((d) => (
                <div key={d} className="py-2">
                  {formatDay(d, { weekday: 'short' })}
                </div>
              ))}
            </div>
            <div className="grid grid-cols-7">
              {days.map((day) => (
                <DayCell
                  key={day}
                  day={day}
                  view={view}
                  isToday={day === today}
                  isPast={day < today}
                  outside={view === 'month' && !sameMonth(day, anchor)}
                  entries={entriesByDay.get(day) ?? []}
                />
              ))}
            </div>
          </section>

          <ReadyRail posts={unscheduled} />
        </div>

        <DragOverlay dropAnimation={null}>
          {dragging?.kind === 'post' && <RailCard post={dragging.post} overlay />}
          {dragging?.kind === 'publication' && <EntryChip entry={dragging.entry} overlay />}
        </DragOverlay>
      </DndContext>

      <PublishDialog post={scheduling?.post ?? null} initialScheduleLocal={scheduling?.at ?? null} onClose={() => setScheduling(null)} />
    </>
  );
}

function DayCell({ day, view, isToday, isPast, outside, entries }: { day: DayKey; view: View; isToday: boolean; isPast: boolean; outside: boolean; entries: Entry[] }) {
  const { setNodeRef, isOver } = useDroppable({ id: `day:${day}`, data: { day }, disabled: isPast });
  const visible = view === 'month' ? entries.slice(0, 3) : entries;

  return (
    <div
      ref={setNodeRef}
      className={cn(
        'flex flex-col gap-1 border-r border-b p-1.5 transition-colors [&:nth-child(7n)]:border-r-0',
        view === 'month' ? 'min-h-28' : 'min-h-80',
        outside && 'bg-muted/30',
        isPast && 'bg-muted/20',
        isOver && 'bg-teal-50 ring-2 ring-teal-400 ring-inset dark:bg-teal-400/10',
      )}
    >
      <span
        className={cn(
          'flex size-6 items-center justify-center self-end rounded-full text-xs tabular-nums',
          outside || isPast ? 'text-muted-foreground/60' : 'text-muted-foreground',
          isToday && 'bg-primary font-semibold text-primary-foreground',
        )}
      >
        {Number(day.slice(8))}
      </span>
      {visible.map((entry) => (
        <DraggableEntry key={entry.publication.id} entry={entry} />
      ))}
      {entries.length > visible.length && <span className="px-1 text-[11px] text-muted-foreground">+{entries.length - visible.length} more</span>}
    </div>
  );
}

function DraggableEntry({ entry }: { entry: Entry }) {
  const movable = entry.publication.status === 'Scheduled';
  const { setNodeRef, attributes, listeners, isDragging } = useDraggable({ id: `pub:${entry.publication.id}`, data: { entry }, disabled: !movable });
  return (
    <div ref={setNodeRef} {...(movable ? { ...attributes, ...listeners } : {})} className={cn(isDragging && 'opacity-30', movable && 'cursor-grab touch-none')}>
      <EntryChip entry={entry} />
    </div>
  );
}

function EntryChip({ entry, overlay }: { entry: Entry; overlay?: boolean }) {
  const { publication, post, time } = entry;
  const format = post ? FORMAT_STYLE[post.format] : { tone: 'gray' as Tone, icon: CalendarDays };
  const status = PUBLICATION_STYLE[publication.status];
  const FormatIcon = format.icon;
  const StatusIcon = status.icon;
  const failed = publication.status === 'Failed' || publication.status === 'PartiallyPublished';
  const reach = usePublicationReach().data?.get(publication.id);
  const reachText = reach ? ` · ${formatCount(reach.reach)} reached · ${formatCount(reach.engagements)} engagements` : '';

  const body = (
    <span
      className={cn(
        'flex w-full items-center gap-1 overflow-hidden rounded-md py-0.5 pr-1.5 pl-1 text-[11px] leading-tight',
        TONES[format.tone].soft,
        failed && 'ring-1 ring-red-500',
        overlay && 'w-48 shadow-lg',
      )}
      title={`${status.label} · ${publication.pageName}${reachText}${publication.lastError ? ` · ${publication.lastError}` : ''}`}
    >
      <FormatIcon className="size-3 shrink-0" aria-hidden="true" />
      <span className="font-semibold whitespace-nowrap tabular-nums">{formatTime(time)}</span>
      <span className="truncate">{post?.headline ?? 'Post'}</span>
      {reach && reach.reach > 0 && (
        <span className="ml-auto inline-flex shrink-0 items-center gap-0.5 font-medium tabular-nums opacity-80">
          <Users className="size-2.5" aria-hidden="true" />
          {formatCount(reach.reach)}
        </span>
      )}
      <StatusIcon className={cn('ml-auto size-3 shrink-0', TONES[status.tone].text, status.pulse && 'animate-pulse')} aria-label={status.label} />
    </span>
  );

  return overlay ? body : (
    <Link href={`/library/${publication.postId}`} className="block rounded-md focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none">
      {body}
    </Link>
  );
}

function ReadyRail({ posts }: { posts: Post[] }) {
  return (
    <aside className="space-y-3" aria-label="Ready to schedule">
      <div className="flex items-center gap-2">
        <IconTile icon={FolderOpen} tone="amber" size="sm" />
        <h2 className="text-sm font-semibold">Ready to schedule</h2>
        <span className="ml-auto text-xs text-muted-foreground">Drag onto a day</span>
      </div>
      {posts.length === 0 ? (
        <EmptyState
          icon={Sparkles}
          tone="coral"
          title="Nothing waiting"
          description="Saved posts without a schedule show up here."
          className="py-8"
          action={
            <Link href="/create/new" className={buttonVariants({ variant: 'ai', size: 'sm' })}>
              <Sparkles className="size-3.5" /> Create content
            </Link>
          }
        />
      ) : (
        <div className="grid max-h-[36rem] grid-cols-2 gap-2 overflow-y-auto pr-1 sm:grid-cols-3 xl:grid-cols-1">
          {posts.map((post) => (
            <DraggablePost key={post.id} post={post} />
          ))}
        </div>
      )}
    </aside>
  );
}

function DraggablePost({ post }: { post: Post }) {
  const { setNodeRef, attributes, listeners, isDragging } = useDraggable({ id: `post:${post.id}`, data: { post } });
  return (
    <div ref={setNodeRef} {...attributes} {...listeners} className={cn('cursor-grab touch-none', isDragging && 'opacity-30')}>
      <RailCard post={post} />
    </div>
  );
}

function RailCard({ post, overlay }: { post: Post; overlay?: boolean }) {
  const thumb = post.assets.find((a) => a.role === 'Thumbnail')?.url ?? post.assets.find((a) => a.role === 'Image')?.url;
  return (
    <div className={cn('flex items-center gap-2 rounded-xl border bg-card p-1.5 transition-shadow hover:shadow-sm', overlay && 'w-64 shadow-xl')}>
      <div className={cn('h-14 w-10 shrink-0 overflow-hidden rounded-lg', TONES[FORMAT_STYLE[post.format].tone].soft)}>
        {/* eslint-disable-next-line @next/next/no-img-element -- our own media host */}
        {thumb && <img src={thumb} alt="" className="size-full object-cover" loading="lazy" />}
      </div>
      <div className="min-w-0 flex-1 space-y-1">
        <p className="line-clamp-2 text-xs leading-snug font-medium">{post.headline}</p>
        <FormatBadge format={post.format} />
      </div>
      <GripVertical className="size-4 shrink-0 text-muted-foreground/60" aria-hidden="true" />
    </div>
  );
}
