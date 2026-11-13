import type { Metadata } from 'next';
import { Suspense } from 'react';
import { Skeleton } from '@/components/ui/skeleton';
import { PostDetail } from '@/features/library/components/post-detail';

export const metadata: Metadata = { title: 'Post' };

export default function PostPage() {
  // The detail reads the route param on the client; the boundary keeps the static shell prerenderable.
  return (
    <Suspense fallback={<Skeleton className="h-[70vh] w-full" />}>
      <PostDetail />
    </Suspense>
  );
}
