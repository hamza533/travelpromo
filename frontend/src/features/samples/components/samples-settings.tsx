'use client';

import { Lightbulb } from 'lucide-react';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import { usePermissions } from '@/features/team/api';
import { useAgencySamples } from '../api';
import { SampleCard } from './sample-card';
import type { PostFormat } from '@/features/library/types';

const FORMATS: PostFormat[] = ['Reel', 'ImagePost', 'Carousel', 'Story'];

/** Settings → Sample posts: one example per format that guides every campaign's drafts. */
export function SamplesSettings() {
  const samples = useAgencySamples();
  const { canEdit } = usePermissions();

  return (
    <div className="space-y-4">
      <div className="space-y-2 rounded-2xl border bg-card p-4 text-sm">
        <p className="font-medium">Show the AI the kind of posts you like</p>
        <p className="text-muted-foreground">
          Add one example for each format, such as a post of yours that did well or one from a brand you admire. The AI reads its style (hook, tone,
          amount of text, emojis, call to action, and for Reels the pace and music mood) and new drafts follow it. It never copies the
          example’s places, prices or wording. Colors, fonts and your logo still come from your brand kit. A campaign can use a different sample.
        </p>
        <p className="flex items-start gap-1.5 text-xs text-muted-foreground">
          <Lightbulb className="mt-0.5 size-3.5 shrink-0 text-amber-500" /> Pasting the example’s caption helps the AI match your voice.
        </p>
        {!canEdit && <p className="text-xs text-muted-foreground">Only owners and editors can change samples.</p>}
      </div>

      {samples.isPending && (
        <div className="grid gap-4 md:grid-cols-2">
          {FORMATS.map((f) => (
            <Skeleton key={f} className="h-64 rounded-2xl" />
          ))}
        </div>
      )}
      {samples.isError && (
        <Alert variant="destructive">
          <AlertDescription>{errorMessage(samples.error)}</AlertDescription>
        </Alert>
      )}
      {samples.data && (
        <div className="grid gap-4 md:grid-cols-2">
          {FORMATS.map((format) => (
            <SampleCard key={format} format={format} scope="Agency" sample={samples.data.find((s) => s.format === format)} canEdit={canEdit} />
          ))}
        </div>
      )}
    </div>
  );
}
