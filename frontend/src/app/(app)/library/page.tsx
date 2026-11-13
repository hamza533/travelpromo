import type { Metadata } from 'next';
import { Suspense } from 'react';
import { Skeleton } from '@/components/ui/skeleton';
import { LibraryPage } from '@/features/library/components/library-page';

export const metadata: Metadata = { title: 'Library' };

export default function Library() {
  // Reads ?folder= (request data), so the page streams in behind a boundary.
  return (
    <Suspense fallback={<Skeleton className="h-[36rem] w-full" />}>
      <LibraryPage />
    </Suspense>
  );
}
