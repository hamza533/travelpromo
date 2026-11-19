'use client';

import { Archive, ArchiveRestore, ExternalLink, Save } from 'lucide-react';
import Link from 'next/link';
import { useState } from 'react';
import { toast } from 'sonner';
import { NativeSelect } from '@/components/native-select';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Field, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { useTeam } from '@/features/team/api';
import { useUpdateConversation, type ConversationDetail, type Lead, type LeadStatus } from '../api';

const LEAD_STATUSES: { id: LeadStatus; label: string }[] = [
  { id: 'New', label: 'New' },
  { id: 'Qualified', label: 'Interested' },
  { id: 'Booked', label: 'Booked' },
  { id: 'Lost', label: 'Not going ahead' },
];

const FIELDS: { key: Exclude<keyof Lead, 'groupSize' | 'notes'>; label: string; placeholder: string }[] = [
  { key: 'name', label: 'Name', placeholder: 'Their name' },
  { key: 'travelDates', label: 'Travel dates', placeholder: 'Early June' },
  { key: 'budget', label: 'Budget', placeholder: 'PKR 90,000 per person' },
  { key: 'pickupCity', label: 'Starting from', placeholder: 'Lahore' },
];

/** Lead details for the chat: what the team (or the assistant) learned about the trip. */
export function LeadPanel({ d, canEdit, className }: { d: ConversationDetail; canEdit: boolean; className?: string }) {
  const c = d.conversation;
  const update = useUpdateConversation(c.id);
  const team = useTeam();
  // Keyed by the saved values so assistant updates show up when nothing is being edited.
  const [lead, setLead] = useState<Lead>(d.lead);
  const [savedLead, setSavedLead] = useState(d.lead);
  if (JSON.stringify(savedLead) !== JSON.stringify(d.lead)) {
    setSavedLead(d.lead);
    setLead(d.lead);
  }
  const dirty = JSON.stringify(lead) !== JSON.stringify(d.lead);
  const disabled = !canEdit || update.isPending;

  const save = (body: Parameters<typeof update.mutate>[0], message: string) =>
    update.mutate(body, { onSuccess: () => toast.success(message), onError: (e) => toast.error(errorMessage(e)) });

  return (
    <aside className={cn('min-h-0 flex-col gap-4 overflow-y-auto rounded-2xl border bg-card p-4', className)} aria-label="Lead details">
      <div className="space-y-2">
        <p className="text-xs font-semibold tracking-wide text-muted-foreground uppercase">Lead</p>
        <NativeSelect
          aria-label="Lead status"
          value={c.leadStatus}
          disabled={disabled}
          onChange={(e) => save({ leadStatus: e.target.value as LeadStatus }, 'Lead status updated.')}
        >
          {LEAD_STATUSES.map((s) => (
            <option key={s.id} value={s.id}>{s.label}</option>
          ))}
        </NativeSelect>
        <NativeSelect
          aria-label="Assigned to"
          value={c.assignedUserId ?? ''}
          disabled={disabled}
          onChange={(e) => save(e.target.value ? { assignedUserId: e.target.value } : { unassign: true }, e.target.value ? 'Assigned.' : 'Unassigned.')}
        >
          <option value="">Not assigned</option>
          {team.data?.members.map((m) => (
            <option key={m.userId} value={m.userId}>{m.isYou ? `${m.fullName} (you)` : m.fullName}</option>
          ))}
        </NativeSelect>
      </div>

      <div className="space-y-3">
        {FIELDS.map((f) => (
          <Field key={f.key}>
            <FieldLabel htmlFor={`lead-${f.key}`} className="text-xs">{f.label}</FieldLabel>
            <Input id={`lead-${f.key}`} value={lead[f.key] ?? ''} placeholder={f.placeholder} disabled={disabled}
              onChange={(e) => setLead({ ...lead, [f.key]: e.target.value || null })} />
          </Field>
        ))}
        <Field>
          <FieldLabel htmlFor="lead-groupSize" className="text-xs">People</FieldLabel>
          <Input id="lead-groupSize" type="number" min={1} max={500} value={lead.groupSize ?? ''} disabled={disabled}
            onChange={(e) => setLead({ ...lead, groupSize: e.target.value ? Number(e.target.value) : null })} />
        </Field>
        <Field>
          <FieldLabel htmlFor="lead-notes" className="text-xs">Notes</FieldLabel>
          <Textarea id="lead-notes" rows={3} value={lead.notes ?? ''} disabled={disabled} onChange={(e) => setLead({ ...lead, notes: e.target.value || null })} />
        </Field>
        {canEdit && (
          <Button size="sm" className="w-full" disabled={!dirty || update.isPending} onClick={() => save({ lead }, 'Lead details saved.')}>
            <Save className="size-4" /> Save details
          </Button>
        )}
      </div>

      {d.summary && (
        <div className="space-y-1">
          <p className="text-xs font-semibold tracking-wide text-muted-foreground uppercase">Summary</p>
          <p className="text-sm text-muted-foreground">{d.summary}</p>
        </div>
      )}

      <div className="space-y-2 border-t pt-3">
        {(d.sourceTourId || d.sourcePostId) && (
          <div className="flex flex-wrap gap-2 text-xs">
            {d.sourcePostId && (
              <Link href={`/library/${d.sourcePostId}`} className="inline-flex items-center gap-1 text-emerald-700 hover:underline dark:text-emerald-400">
                Post they saw <ExternalLink className="size-3" />
              </Link>
            )}
            {d.sourceTourId && (
              <Link href="/tours" className="inline-flex items-center gap-1 text-emerald-700 hover:underline dark:text-emerald-400">
                {c.tourTitle ?? 'Tour'} <ExternalLink className="size-3" />
              </Link>
            )}
          </div>
        )}
        <label className="flex items-start gap-2 text-xs">
          <Checkbox
            checked={d.followUpOptIn}
            disabled={disabled || c.optedOut}
            onCheckedChange={(on) => save({ followUpOptIn: on === true }, on ? 'Marked: happy to get updates.' : 'Updates turned off for this customer.')}
          />
          <span>Customer is happy to get updates (needed for follow-ups after 24 hours)</span>
        </label>
        {canEdit &&
          (c.status === 'Closed' ? (
            <Button size="sm" variant="outline" className="w-full" disabled={disabled} onClick={() => save({ status: 'Open' }, 'Chat reopened.')}>
              <ArchiveRestore className="size-4" /> Reopen chat
            </Button>
          ) : (
            <Button size="sm" variant="ghost" className="w-full text-muted-foreground" disabled={disabled} onClick={() => save({ status: 'Closed' }, 'Chat closed.')}>
              <Archive className="size-4" /> Close chat
            </Button>
          ))}
      </div>
    </aside>
  );
}
