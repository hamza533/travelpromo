import type { Metadata } from 'next';
import { TeamSettings } from '@/features/team/components/team-settings';

export const metadata: Metadata = { title: 'Team' };

export default function TeamPage() {
  return <TeamSettings />;
}
