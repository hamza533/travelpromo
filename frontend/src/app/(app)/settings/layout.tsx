import { Settings } from 'lucide-react';
import { PageHeader } from '@/components/page-header';
import { SettingsNav } from '@/features/settings/components/settings-nav';

export default function SettingsLayout({ children }: LayoutProps<'/settings'>) {
  return (
    <>
      <PageHeader title="Settings" description="Your agency, brand, content defaults and account." icon={Settings} tone="slate" />
      <div className="grid gap-8 lg:grid-cols-[210px_minmax(0,1fr)]">
        <SettingsNav />
        <div className="min-w-0">{children}</div>
      </div>
    </>
  );
}
