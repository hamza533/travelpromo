import type { Metadata } from 'next';
import { Suspense } from 'react';
import { Skeleton } from '@/components/ui/skeleton';
import { StudioReview } from '@/features/studio/components/studio-review';

export const metadata: Metadata = { title: 'Studio' };

export default function StudioPage() {
  // The studio reads the route param on the client; the boundary keeps the static shell prerenderable.
  return (
    <Suspense fallback={<Skeleton className="h-[36rem] w-full" />}>
      <StudioReview />
    </Suspense>
  );
}
