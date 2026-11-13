import type { Metadata } from 'next';
import { Suspense } from 'react';
import { AcceptInvite } from '@/features/team/components/accept-invite';

export const metadata: Metadata = { title: 'Join your team' };

export default function InvitePage() {
  // Reads the token from the URL on the client; the boundary keeps the shell prerenderable.
  return (
    <Suspense>
      <AcceptInvite />
    </Suspense>
  );
}
