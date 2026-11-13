import type { Metadata } from 'next';
import { PreferencesForm } from '@/features/settings/components/preferences-form';

export const metadata: Metadata = { title: 'Preferences' };

export default function PreferencesSettingsPage() {
  return <PreferencesForm />;
}
