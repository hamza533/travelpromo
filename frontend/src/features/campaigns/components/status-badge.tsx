import { CircleAlert, Eye, Loader2, PencilLine, type LucideIcon } from 'lucide-react';
import { ToneBadge } from '@/components/tone-badge';
import type { Tone } from '@/lib/tones';
import type { CampaignStatus } from '../types';

const STYLES: Record<CampaignStatus, { label: string; tone: Tone; icon: LucideIcon; spin?: boolean }> = {
  Draft: { label: 'Draft', tone: 'gray', icon: PencilLine },
  Generating: { label: 'Generating', tone: 'coral', icon: Loader2, spin: true },
  AwaitingReview: { label: 'Ready for review', tone: 'amber', icon: Eye },
  Revising: { label: 'Revising', tone: 'coral', icon: Loader2, spin: true },
  Failed: { label: 'Failed', tone: 'red', icon: CircleAlert },
};

export function StatusBadge({ status, className }: { status: CampaignStatus; className?: string }) {
  const { label, tone, icon, spin } = STYLES[status];
  return (
    <ToneBadge tone={tone} icon={icon} spin={spin} className={className}>
      {label}
    </ToneBadge>
  );
}
