'use client';

import { BellRing, CheckCircle2, Clock, ExternalLink, Save, TriangleAlert, XCircle } from 'lucide-react';
import { useState } from 'react';
import { toast } from 'sonner';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { IconTile } from '@/components/ui/icon-tile';
import { Skeleton } from '@/components/ui/skeleton';
import { Switch } from '@/components/ui/switch';
import { Textarea } from '@/components/ui/textarea';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import type { Tone } from '@/lib/tones';
import { useFollowUps, useUpdateFollowUps, type FollowUps, type TemplateStatus } from '../api';

const STATUS: Record<TemplateStatus, { label: string; tone: Tone; icon: typeof Clock }> = {
  Draft: { label: 'Not sent for approval', tone: 'gray', icon: Clock },
  Pending: { label: 'Waiting for Meta’s approval', tone: 'amber', icon: Clock },
  Approved: { label: 'Approved', tone: 'emerald', icon: CheckCircle2 },
  Rejected: { label: 'Rejected by Meta', tone: 'red', icon: XCircle },
  Paused: { label: 'Paused by Meta', tone: 'orange', icon: TriangleAlert },
  Disabled: { label: 'Disabled by Meta', tone: 'red', icon: XCircle },
};

export const usdPrice = (value: number | null) => (value === null ? null : `about $${value.toFixed(value < 0.1 ? 4 : 2)}`);

/** Settings → WhatsApp: approved follow-ups for customers who went quiet for more than 24 hours. */
export function FollowUpsCard({ isOwner }: { isOwner: boolean }) {
  const followUps = useFollowUps();
  if (followUps.isPending) return <Skeleton className="h-48 w-full" />;
  if (followUps.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(followUps.error)}</AlertDescription>
      </Alert>
    );
  }
  return <Editor key={JSON.stringify(followUps.data.templates.map((t) => [t.id, t.status, t.body])) + followUps.data.enabled} saved={followUps.data} isOwner={isOwner} />;
}

function Editor({ saved, isOwner }: { saved: FollowUps; isOwner: boolean }) {
  const still = saved.templates.find((t) => t.purpose === 'StillInterested');
  const update = saved.templates.find((t) => t.purpose === 'EnquiryUpdate');
  const [enabled, setEnabled] = useState(saved.enabled);
  const [stillText, setStillText] = useState(still?.body ?? 'Hi {{1}}! Are you still interested in {{2}}? Reply here and we’ll help you plan your trip.');
  const [updateText, setUpdateText] = useState(update?.body ?? 'Hi {{1}}, an update on your enquiry about {{2}}: {{3}}. Reply here if you have any questions.');
  const [error, setError] = useState<string | null>(null);
  const save = useUpdateFollowUps();
  const disabled = !isOwner || save.isPending;

  const onSave = () => {
    setError(null);
    save.mutate(
      { enabled, stillInterestedText: stillText.replaceAll('’', "'"), enquiryUpdateText: updateText.replaceAll('’', "'") },
      {
        onSuccess: (d) =>
          toast.success(d.enabled ? 'Saved. New texts were sent to Meta for approval; this usually takes minutes to a day.' : 'Follow-ups switched off.'),
        onError: (e) => {
          const found: Record<string, string> = {};
          applyFieldErrors(e, (name, err) => (found[name] = err.message), ['enabled', 'stillInterestedText', 'enquiryUpdateText'] as const);
          setError(Object.values(found)[0] ?? errorMessage(e));
        },
      },
    );
  };

  const m = saved.thisMonth;
  return (
    <Card>
      <CardHeader className="flex flex-row items-start gap-3">
        <IconTile icon={BellRing} tone="amber" size="lg" solid={saved.enabled} />
        <div className="flex-1 space-y-1">
          <CardTitle>Follow-ups</CardTitle>
          <CardDescription>
            After 24 hours without a message from the customer, WhatsApp only allows texts Meta approved in advance. Follow-ups go
            only to customers who agreed to receive updates, and Meta charges your WhatsApp account for each one.
          </CardDescription>
        </div>
        <Switch checked={enabled} onCheckedChange={setEnabled} disabled={disabled || (!saved.connected && !enabled)} aria-label="Follow-ups" />
      </CardHeader>
      <CardContent>
        <FieldGroup>
          {!saved.connected && <p className="text-sm text-muted-foreground">Connect your WhatsApp Business number above to use follow-ups.</p>}
          <div className="grid gap-4 sm:grid-cols-2">
            {[
              { id: 'still', label: '“Still interested?”', text: stillText, set: setStillText, template: still, price: saved.rates.marketing, kind: 'marketing', hint: '{{1}} name · {{2}} tour' },
              { id: 'update', label: 'Enquiry update', text: updateText, set: setUpdateText, template: update, price: saved.rates.utility, kind: 'utility', hint: '{{1}} name · {{2}} tour · {{3}} your update' },
            ].map((t) => {
              const s = t.template ? STATUS[t.template.status] : null;
              return (
                <Field key={t.id}>
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <FieldLabel htmlFor={`fu-${t.id}`}>{t.label}</FieldLabel>
                    {s && <ToneBadge tone={s.tone} icon={s.icon}>{s.label}</ToneBadge>}
                  </div>
                  <Textarea id={`fu-${t.id}`} rows={3} maxLength={1024} value={t.text} disabled={disabled} onChange={(e) => t.set(e.target.value)} />
                  <FieldDescription>
                    {t.hint}. Meta {t.kind} message{usdPrice(t.price) ? `, ${usdPrice(t.price)} each` : ''}.
                  </FieldDescription>
                  {t.template?.rejectionReason && <FieldError errors={[{ message: t.template.rejectionReason }]} />}
                </Field>
              );
            })}
          </div>
          <p className="text-xs text-muted-foreground">
            Changing a text sends it to Meta for approval again. {saved.rates.marketing === null && 'Prices depend on your country: '}
            <a href={saved.rates.rateCardUrl} target="_blank" rel="noreferrer" className="inline-flex items-center gap-0.5 underline">
              Meta’s prices <ExternalLink className="size-3" />
            </a>
          </p>
          <div className="rounded-xl bg-muted/60 p-3 text-xs text-muted-foreground">
            This month: {m.replies} replies ({Math.max(0, m.freeReplies - m.replies)} of {m.freeReplies} free left) · {m.followUps} follow-ups
          </div>
          {error && <FieldError errors={[{ message: error }]} />}
          {isOwner && (
            <Button className="w-fit" disabled={save.isPending} onClick={onSave}>
              <Save className="size-4" /> {save.isPending ? 'Saving…' : 'Save follow-ups'}
            </Button>
          )}
        </FieldGroup>
      </CardContent>
    </Card>
  );
}
