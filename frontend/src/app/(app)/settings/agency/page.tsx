import type { Metadata } from 'next';
import { AgencyProfileForm } from '@/features/settings/components/agency-profile-form';

export const metadata: Metadata = { title: 'Agency settings' };

export default function AgencySettingsPage() {
  return <AgencyProfileForm />;
}
