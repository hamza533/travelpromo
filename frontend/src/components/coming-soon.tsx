import type { LucideIcon } from 'lucide-react';
import { EmptyState } from '@/components/empty-state';
import { PageHeader } from '@/components/page-header';
import type { Tone } from '@/lib/tones';

/** Placeholder for sections that land in a later phase, so the navigation already shows the full product. */
export function ComingSoon({ title, description, icon, tone, detail }: { title: string; description: string; icon: LucideIcon; tone: Tone; detail: string }) {
  return (
    <>
      <PageHeader title={title} description={description} icon={icon} tone={tone} />
      <EmptyState icon={icon} tone={tone} title="Coming soon" description={detail} />
    </>
  );
}
