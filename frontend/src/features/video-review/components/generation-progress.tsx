'use client';

import { Clapperboard, ImageIcon, Loader2, PenLine } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Card, CardContent } from '@/components/ui/card';

/**
 * Shown while a round is being made; the parent polls. Before the first draft arrives it's a full
 * card; once drafts start arriving (images first, videos last) it shrinks to a progress strip above
 * the preview so the ready ones can be reviewed meanwhile.
 */
export function GenerationProgress({
  startedAt,
  revising,
  postCount = 3,
  readyCount = 0,
}: {
  startedAt: string;
  revising: boolean;
  postCount?: number;
  readyCount?: number;
}) {
  const STEPS = [
    { icon: PenLine, label: 'Writing hooks & captions', hint: 'Three ideas: Adventure, Luxury and Value' },
    { icon: ImageIcon, label: 'Picking media', hint: 'Your library and/or royalty-free stock' },
    { icon: Clapperboard, label: `Making ${postCount} drafts`, hint: 'Images first, videos last. Each one shows up as soon as it’s ready' },
  ];
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, []);

  const elapsed = Math.max(0, Math.floor((now - new Date(startedAt).getTime()) / 1000));
  const clock = `${Math.floor(elapsed / 60)}:${String(elapsed % 60).padStart(2, '0')}`;

  if (readyCount > 0) {
    const done = Math.min(readyCount, postCount);
    return (
      <div className="space-y-2 rounded-xl border border-primary/30 bg-primary/5 p-3" role="status">
        <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
          <span className="flex items-center gap-2 font-medium">
            <Loader2 className="size-4 animate-spin text-primary" />
            {revising ? 'Applying your feedback…' : 'Making your drafts…'} {done} of {postCount} ready
          </span>
          <span className="text-xs text-muted-foreground tabular-nums">{clock} elapsed · videos come last</span>
        </div>
        <div className="h-1.5 overflow-hidden rounded-full bg-primary/15">
          <div className="h-full rounded-full bg-primary transition-[width] duration-500" style={{ width: `${(done / postCount) * 100}%` }} />
        </div>
      </div>
    );
  }

  // Rough guide only until the first draft arrives.
  const active = elapsed < 20 ? 0 : elapsed < 35 ? 1 : 2;

  return (
    <Card>
      <CardContent className="flex flex-col items-center gap-8 py-12 text-center">
        <div className="space-y-2">
          <Loader2 className="mx-auto size-8 animate-spin text-primary" />
          <p className="text-lg font-medium">{revising ? 'Applying your feedback…' : 'Creating your posts…'}</p>
          <p className="text-sm text-muted-foreground" aria-live="polite">
            {clock} elapsed · the first drafts usually appear within a minute. You can leave this page.
          </p>
        </div>
        <ol className="grid w-full max-w-2xl gap-3 text-left sm:grid-cols-3">
          {STEPS.map(({ icon: Icon, label, hint }, i) => (
            <li
              key={label}
              className={`rounded-lg border p-4 transition-opacity ${i === active ? 'border-primary bg-primary/5' : i < active ? 'opacity-60' : 'opacity-40'}`}
            >
              <Icon className="mb-2 size-5 text-primary" />
              <p className="text-sm font-medium">{label}</p>
              <p className="text-xs text-muted-foreground">{hint}</p>
            </li>
          ))}
        </ol>
      </CardContent>
    </Card>
  );
}
