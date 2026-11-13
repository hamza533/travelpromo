import type { Metadata } from 'next';
import { Suspense } from 'react';
import { Skeleton } from '@/components/ui/skeleton';
import { ToursPage } from '@/features/tours/components/tours-page';

export const metadata: Metadata = { title: 'Tours' };

export default function Tours() {
  // Reads ?folder= (request data), so the page streams in behind a boundary.
  return (
    <Suspense fallback={<Skeleton className="h-[36rem] w-full" />}>
      <ToursPage />
    </Suspense>
  );
}
