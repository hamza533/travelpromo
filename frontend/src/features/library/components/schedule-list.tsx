'use client';

import { CalendarClock, CalendarDays, RotateCcw, X } from 'lucide-react';
import Link from 'next/link';
import { toast } from 'sonner';
import { EmptyState } from '@/components/empty-state';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import { formatInZone } from '@/lib/time-zone';
import { useSettings } from '@/features/settings/api';
import { usePublicationAction, usePublications } from '../api';
import type { Publication } from '../types';
import { PublicationStatusBadge } from './publication-status-badge';

/** Upcoming and recent publications across all posts (newest scheduled time first). */
export function ScheduleList() {
  const publications = usePublications();
  const timeZone = useSettings().data?.preferences.timeZone ?? 'UTC';

  if (publications.isPending) return <Skeleton className="h-40 w-full" />;
  if (publications.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(publications.error)}</AlertDescription>
      </Alert>
    );
  }
  if (publications.data.length === 0) {
    return (
      <EmptyState
        icon={CalendarClock}
        tone="sky"
        title="Nothing scheduled yet"
        description="Publish a saved post or drag it onto the calendar to plan it."
        action={
          <Link href="/calendar" className={buttonVariants({ variant: 'soft' })}>
            <CalendarDays className="size-4" /> Open calendar
          </Link>
        }
      />
    );
  }

  return (
    <Card className="divide-y p-0">
      {publications.data.map((p) => (
        <PublicationRow key={p.id} publication={p} timeZone={timeZone} />
      ))}
    </Card>
  );
}

export function PublicationRow({ publication: p, timeZone, linkToPost = true }: { publication: Publication; timeZone: string; linkToPost?: boolean }) {
  const cancel = usePublicationAction('cancel');
  const retry = usePublicationAction('retry');
  const targets = [...p.platforms, ...(p.createAd ? ['Paid ad (paused)'] : [])].join(' + ');

  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2 px-5 py-4">
      <div className="min-w-0 flex-1 space-y-1">
        <div className="flex flex-wrap items-center gap-2">
          <PublicationStatusBadge status={p.status} />
          <span className="text-sm font-medium">{formatInZone(p.scheduledForUtc, timeZone)}</span>
        </div>
        <p className="truncate text-sm text-muted-foreground">
          {p.pageName} · {targets}
          {linkToPost && (
            <>
              {' · '}
              <Link href={`/library/${p.postId}`} className="underline-offset-4 hover:underline">View post</Link>
            </>
          )}
        </p>
        {p.lastError && <p className="text-sm break-words text-destructive">{p.lastError}</p>}
      </div>
      {p.status === 'Scheduled' && (
        <Button
          variant="ghost"
          size="sm"
          disabled={cancel.isPending}
          onClick={() => cancel.mutate(p.id, { onSuccess: () => toast.success('Cancelled.'), onError: (e) => toast.error(errorMessage(e)) })}
        >
          <X className="size-4" /> Cancel
        </Button>
      )}
      {(p.status === 'Failed' || p.status === 'PartiallyPublished') && (
        <Button
          variant="soft"
          size="sm"
          disabled={retry.isPending}
          onClick={() => retry.mutate(p.id, { onSuccess: () => toast.success('Retrying what failed.'), onError: (e) => toast.error(errorMessage(e)) })}
        >
          <RotateCcw className="size-4" /> Retry{p.status === 'PartiallyPublished' ? ' failed part' : ''}
        </Button>
      )}
    </div>
  );
}
