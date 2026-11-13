import type { Metadata } from 'next';
import { Suspense } from 'react';
import { Skeleton } from '@/components/ui/skeleton';
import { MediaPage } from '@/features/media-library/components/media-page';

export const metadata: Metadata = { title: 'Media' };

export default function Media() {
  // Reads ?tab= and ?folder= (request data), so the page streams in behind a boundary.
  return (
    <Suspense fallback={<Skeleton className="h-[36rem] w-full" />}>
      <MediaPage />
    </Suspense>
  );
}
