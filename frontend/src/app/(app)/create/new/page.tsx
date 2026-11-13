import type { Metadata } from 'next';
import { Suspense } from 'react';
import { Skeleton } from '@/components/ui/skeleton';
import { CampaignBuilder } from '@/features/campaigns/components/campaign-builder';

export const metadata: Metadata = { title: 'New campaign' };

export default function NewCampaignPage() {
  // The builder reads ?tour= (request data), so it streams in behind a boundary.
  return (
    <Suspense fallback={<Skeleton className="h-[36rem] w-full" />}>
      <CampaignBuilder />
    </Suspense>
  );
}
