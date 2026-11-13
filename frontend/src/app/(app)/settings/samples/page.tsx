import type { Metadata } from 'next';
import { SamplesSettings } from '@/features/samples/components/samples-settings';

export const metadata: Metadata = { title: 'Sample posts' };

export default function SamplePostsSettingsPage() {
  return <SamplesSettings />;
}
