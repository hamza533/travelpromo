import type { Metadata } from 'next';
import { BrandKitEditor } from '@/features/brand-kit/components/brand-kit-editor';

export const metadata: Metadata = { title: 'Brand kit' };

export default function BrandSettingsPage() {
  return <BrandKitEditor />;
}
