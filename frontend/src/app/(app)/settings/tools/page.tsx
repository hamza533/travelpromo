import type { Metadata } from 'next';
import { ConnectedTools } from '@/features/access-keys/components/connected-tools';

export const metadata: Metadata = { title: 'Connected tools' };

export default function ConnectedToolsPage() {
  return <ConnectedTools />;
}
