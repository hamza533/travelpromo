'use client';

import { Sparkles, Undo2 } from 'lucide-react';
import Link from 'next/link';
import { useState } from 'react';
import { Button, buttonVariants } from '@/components/ui/button';
import { Dialog, DialogBody, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { FORMAT_LABELS, type PostFormat } from '@/features/library/types';
import { Pane } from '@/features/studio/components/studio-panes';
import { useAgencySamples, useCampaignSamples, useDeleteSample, useSamplesByIds } from '../api';
import type { SamplePost } from '../types';
import { SampleCard, SamplePreview, SampleStatusBadge } from './sample-card';

/** Sample chosen for one campaign, per format (sample id). */
export type CampaignSamples = Partial<Record<PostFormat, string>>;

/**
 * Campaign builder: per selected format, the agency's sample (default) or one uploaded just for this
 * campaign. Only read samples guide the AI; one still being read is skipped if generation starts first.
 */
export function StyleSamplesPane({ formats, value, onChange }: { formats: PostFormat[]; value: CampaignSamples; onChange: (next: CampaignSamples) => void }) {
  const agency = useAgencySamples();
  const ownIds = Object.values(value).filter((id): id is string => !!id);
  const own = useSamplesByIds(ownIds);
  const remove = useDeleteSample();
  const [editing, setEditing] = useState<PostFormat | null>(null);

  const ownFor = (f: PostFormat) => own.data?.find((s) => s.id === value[f]);
  const set = (f: PostFormat, sample: SamplePost | null) => {
    const previous = value[f];
    // The replaced campaign sample isn't used by anything: remove it right away.
    if (previous && previous !== sample?.id) remove.mutate(previous);
    onChange({ ...value, [f]: sample?.id });
  };

  return (
    <Pane title="Style samples" icon={Sparkles} tone="amber">
      <ul className="space-y-2">
        {formats.map((f) => {
          const mine = ownFor(f);
          const agencySample = agency.data?.find((s) => s.format === f);
          const shown = mine ?? agencySample;
          return (
            <li key={f} className="rounded-xl border p-2 text-xs">
              <div className="mb-1 flex items-center gap-2">
                <span className="font-medium">{FORMAT_LABELS[f]}</span>
                {shown && <SampleStatusBadge sample={shown} />}
              </div>
              <p className="text-muted-foreground">{mine ? 'A sample just for this campaign.' : agencySample ? 'Your agency sample.' : 'No sample: the AI uses its own judgment.'}</p>
              <div className="mt-1.5 flex flex-wrap gap-1">
                <Button type="button" variant="soft" size="xs" onClick={() => setEditing(f)}>
                  {mine ? 'Change' : 'Use a different one'}
                </Button>
                {mine && (
                  <Button type="button" variant="ghost" size="xs" onClick={() => set(f, null)}>
                    <Undo2 className="size-3" /> {agencySample ? 'Use agency sample' : 'Remove'}
                  </Button>
                )}
              </div>
            </li>
          );
        })}
      </ul>
      <p className="mt-2 text-xs text-muted-foreground">
        Samples guide the writing style, amount of text and pace.{' '}
        <Link href="/settings/samples" className={cn(buttonVariants({ variant: 'link', size: 'sm' }), 'h-auto px-0 text-xs')}>
          Agency samples
        </Link>
      </p>

      <Dialog open={editing !== null} onOpenChange={(o) => !o && setEditing(null)}>
        {editing && (
          <DialogContent className="sm:max-w-md">
            <DialogHeader>
              <DialogTitle>{FORMAT_LABELS[editing]} sample for this campaign</DialogTitle>
              <DialogDescription>Used only for this campaign. Your agency sample stays as it is.</DialogDescription>
            </DialogHeader>
            <DialogBody>
              <SampleCard
                format={editing}
                scope="Campaign"
                sample={ownFor(editing)}
                canEdit
                onUploaded={(s) => set(editing, s)}
                onRemoved={() => onChange({ ...value, [editing]: undefined })}
                className="border-0 p-0"
              />
            </DialogBody>
          </DialogContent>
        )}
      </Dialog>
    </Pane>
  );
}

/** Studio (read-only): the samples a campaign brought; other formats used the agency's samples. */
export function CampaignSamplesPane({ campaignId, hasOwn }: { campaignId: string; hasOwn: boolean }) {
  const samples = useCampaignSamples(campaignId, hasOwn);
  if (!hasOwn) return null;
  return (
    <Pane title="Style samples" icon={Sparkles} tone="amber">
      {samples.isError && <p className="text-xs text-muted-foreground">{errorMessage(samples.error)}</p>}
      <ul className="space-y-2">
        {samples.data?.map((s) => (
          <li key={s.id} className="space-y-1 text-xs">
            <p className="font-medium">{FORMAT_LABELS[s.format]}</p>
            <SamplePreview sample={s} compact />
          </li>
        ))}
      </ul>
      <p className="mt-2 text-xs text-muted-foreground">Other formats used your agency samples.</p>
    </Pane>
  );
}

