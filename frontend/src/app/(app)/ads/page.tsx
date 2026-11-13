import type { Metadata } from 'next';
import { AdsPage } from '@/features/ads/components/ads-page';

export const metadata: Metadata = { title: 'Ads' };

export default function Page() {
  return <AdsPage />;
}
