'use client';

import { ChevronRight, Clapperboard, MapPin, Sparkles } from 'lucide-react';
import Link from 'next/link';
import { EmptyState } from '@/components/empty-state';
import { PageHeader } from '@/components/page-header';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { buttonVariants } from '@/components/ui/button';
import { IconTile } from '@/components/ui/icon-tile';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import type { Tone } from '@/lib/tones';
import { usePermissions } from '@/features/team/api';
import { useCampaigns } from '../api';
import type { CampaignStatus } from '../types';
import { StatusBadge } from './status-badge';

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

/** Card color follows what the campaign needs from you. */
const STATUS_TONE: Record<CampaignStatus, Tone> = {
  Draft: 'slate',
  Generating: 'coral',
  Revising: 'coral',
  AwaitingReview: 'amber',
  Failed: 'red',
};

export function CampaignList() {
  const campaigns = useCampaigns();
  const { canEdit } = usePermissions();

  return (
    <>
      <PageHeader
        title="Create"
        description="Each campaign turns one tour package into branded drafts you review in the studio."
        icon={Sparkles}
        tone="coral"
        actions={
          canEdit && (
            <Link href="/create/new" className={buttonVariants({ variant: 'ai', size: 'lg' })}>
              <Sparkles className="size-4" /> New campaign
            </Link>
          )
        }
      />

      {campaigns.isPending && (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {Array.from({ length: 3 }, (_, i) => (
            <Skeleton key={i} className="h-32 w-full rounded-2xl" />
          ))}
        </div>
      )}

      {campaigns.isError && (
        <Alert variant="destructive">
          <AlertDescription>{errorMessage(campaigns.error)}</AlertDescription>
        </Alert>
      )}

      {campaigns.data?.length === 0 && (
        <EmptyState
          icon={Clapperboard}
          tone="coral"
          title="Start your first campaign"
          description="Add a tour package and get three promo videos to choose from."
          action={
            <Link href="/create/new" className={buttonVariants({ variant: 'ai' })}>
              <Sparkles className="size-4" /> New campaign
            </Link>
          }
        />
      )}

      {!!campaigns.data?.length && (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {campaigns.data.map((campaign) => (
            <Link
              key={campaign.id}
              href={`/create/${campaign.id}`}
              className="group flex flex-col gap-4 rounded-2xl border bg-card p-4 transition-shadow hover:shadow-md focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:outline-none"
            >
              <div className="flex items-start gap-3">
                <IconTile icon={MapPin} tone={STATUS_TONE[campaign.status]} size="lg" />
                <div className="min-w-0 flex-1">
                  <p className="truncate font-semibold">{campaign.title}</p>
                  <p className="truncate text-sm text-muted-foreground">{campaign.destination}</p>
                </div>
                <ChevronRight className="size-4 text-muted-foreground transition-transform group-hover:translate-x-0.5" />
              </div>
              <div className="mt-auto flex flex-wrap items-center justify-between gap-2">
                <StatusBadge status={campaign.status} />
                <span className="text-xs text-muted-foreground">
                  Round {campaign.generationRound} · {dateFormat.format(new Date(campaign.updatedAt))}
                </span>
              </div>
            </Link>
          ))}
        </div>
      )}
    </>
  );
}
