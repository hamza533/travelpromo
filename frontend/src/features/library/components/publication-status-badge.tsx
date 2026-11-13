import { CalendarClock, CheckCircle2, CircleAlert, Send, XCircle, type LucideIcon } from 'lucide-react';
import { ToneBadge } from '@/components/tone-badge';
import type { Tone } from '@/lib/tones';
import type { PublicationStatus } from '../types';

export const PUBLICATION_STYLE: Record<PublicationStatus, { label: string; tone: Tone; icon: LucideIcon; pulse?: boolean }> = {
  Scheduled: { label: 'Scheduled', tone: 'sky', icon: CalendarClock },
  Publishing: { label: 'Publishing', tone: 'amber', icon: Send, pulse: true },
  Published: { label: 'Published', tone: 'emerald', icon: CheckCircle2 },
  PartiallyPublished: { label: 'Partly published', tone: 'orange', icon: CircleAlert },
  Failed: { label: 'Failed', tone: 'red', icon: CircleAlert },
  Cancelled: { label: 'Cancelled', tone: 'gray', icon: XCircle },
};

export function PublicationStatusBadge({ status, className }: { status: PublicationStatus; className?: string }) {
  const { label, tone, icon, pulse } = PUBLICATION_STYLE[status];
  return (
    <ToneBadge tone={tone} icon={pulse ? undefined : icon} pulse={pulse} className={className}>
      {label}
    </ToneBadge>
  );
}
