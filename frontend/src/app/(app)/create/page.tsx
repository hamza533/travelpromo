import type { Metadata } from 'next';
import { CampaignList } from '@/features/campaigns/components/campaign-list';

export const metadata: Metadata = { title: 'Create' };

export default function CreatePage() {
  return <CampaignList />;
}
