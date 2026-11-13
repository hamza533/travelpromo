import type { Metadata } from 'next';
import { Suspense } from 'react';
import { Skeleton } from '@/components/ui/skeleton';
import { MetaAccounts } from '@/features/meta-integrations/components/meta-accounts';

export const metadata: Metadata = { title: 'Meta accounts' };

export default function IntegrationsPage() {
  // Reads ?connect= / ?metaError= (the Facebook Login return), so it renders behind a boundary.
  return (
    <Suspense fallback={<Skeleton className="h-96 w-full" />}>
      <MetaAccounts />
    </Suspense>
  );
}
