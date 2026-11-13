import { ShieldCheck } from 'lucide-react';
import type { Metadata } from 'next';
import { AuthCard } from '@/features/auth/components/auth-card';

export const metadata: Metadata = { title: 'Data deletion' };

/**
 * Status page Facebook links people to after a data-deletion request (the API's
 * /api/meta/data-deletion callback returns this URL with a confirmation code).
 */
export default function MetaDeletionPage() {
  return (
    <AuthCard title="Your Facebook data was deleted" description="TravelPromo processed the deletion request Facebook sent us.">
      <div className="flex gap-3 text-sm text-muted-foreground">
        <ShieldCheck className="size-5 shrink-0 text-emerald-500" aria-hidden="true" />
        <p>
          Your connections to Facebook Pages, Instagram accounts and ad accounts were removed immediately, and unfinished sign-ins were
          discarded. Posts already published on Facebook or Instagram are managed there. Keep the confirmation code from the link you
          followed if you contact us about this request.
        </p>
      </div>
    </AuthCard>
  );
}
