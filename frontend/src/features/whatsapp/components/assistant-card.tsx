'use client';

import { Bot, Clock, Lock, Mic, Save } from 'lucide-react';
import Link from 'next/link';
import { useState } from 'react';
import { toast } from 'sonner';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Checkbox } from '@/components/ui/checkbox';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { IconTile } from '@/components/ui/icon-tile';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { Switch } from '@/components/ui/switch';
import { Textarea } from '@/components/ui/textarea';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { useUpdateWhatsAppAssistant, useWhatsAppAssistant, type AssistantMode, type WhatsAppAssistant } from '../api';

const MODES: { id: AssistantMode; title: string; text: string }[] = [
  { id: 'Off', title: 'Off', text: 'Your team answers every chat.' },
  { id: 'Suggest', title: 'Suggest replies', text: 'The assistant drafts each reply; a team member checks it and presses Send.' },
  { id: 'Auto', title: 'Reply automatically', text: 'The assistant answers right away, day and night, and hands over to your team when needed.' },
];

const DAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
const FIELDS = ['mode', 'knowledgeText', 'handoverMessage', 'afterHoursMessage', 'maxAiRepliesBeforeHandover', 'openDays', 'opensAt', 'closesAt'] as const;

/** Settings → WhatsApp: the AI assistant that answers customer chats. */
export function AssistantCard({ isOwner }: { isOwner: boolean }) {
  const assistant = useWhatsAppAssistant();
  if (assistant.isPending) return <Skeleton className="h-64 w-full" />;
  if (assistant.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(assistant.error)}</AlertDescription>
      </Alert>
    );
  }
  const a = assistant.data;
  return <Editor key={JSON.stringify(a)} saved={a} isOwner={isOwner} />;
}

function Editor({ saved, isOwner }: { saved: WhatsAppAssistant; isOwner: boolean }) {
  const [v, setV] = useState({
    mode: saved.mode,
    voiceNotesEnabled: saved.voiceNotesEnabled,
    knowledgeText: saved.knowledgeText ?? '',
    handoverMessage: saved.handoverMessage ?? '',
    afterHoursMessage: saved.afterHoursMessage ?? '',
    maxAiRepliesBeforeHandover: saved.maxAiRepliesBeforeHandover,
    notifyByEmailOnHandover: saved.notifyByEmailOnHandover,
    openDays: saved.openDays,
    allDay: !saved.opensAt,
    opensAt: saved.opensAt ?? '09:00',
    closesAt: saved.closesAt ?? '21:00',
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const update = useUpdateWhatsAppAssistant();
  const disabled = !isOwner || update.isPending;
  const canRun = saved.connected && saved.modelAvailable;

  const onSave = () => {
    setErrors({});
    update.mutate(
      {
        mode: v.mode,
        voiceNotesEnabled: v.voiceNotesEnabled,
        knowledgeText: v.knowledgeText.trim() || null,
        handoverMessage: v.handoverMessage.trim() || null,
        afterHoursMessage: v.afterHoursMessage.trim() || null,
        maxAiRepliesBeforeHandover: v.maxAiRepliesBeforeHandover,
        notifyByEmailOnHandover: v.notifyByEmailOnHandover,
        openDays: v.openDays,
        opensAt: v.allDay ? null : v.opensAt,
        closesAt: v.allDay ? null : v.closesAt,
      },
      {
        onSuccess: (a) => toast.success(a.mode === 'Off' ? 'Assistant settings saved.' : a.mode === 'Auto' ? 'The assistant now replies to customers.' : 'The assistant now drafts replies for your team.'),
        onError: (error) => {
          const found: Record<string, string> = {};
          applyFieldErrors(error, (name, e) => (found[name] = e.message), FIELDS);
          setErrors(found);
          if (!Object.keys(found).length) toast.error(errorMessage(error));
        },
      },
    );
  };

  const toggleDay = (i: number) => setV({ ...v, openDays: v.openDays ^ (1 << i) });

  return (
    <Card>
      <CardHeader className="flex flex-row items-start gap-3">
        <IconTile icon={Bot} tone="violet" size="lg" solid={saved.mode !== 'Off'} />
        <div className="flex-1 space-y-1">
          <CardTitle>AI assistant</CardTitle>
          <CardDescription>
            Answers customer questions on WhatsApp using your tours and the notes below, and collects travel dates, group size and
            starting city. It never confirms bookings or takes payments, and passes the chat to your team when a person is needed.
          </CardDescription>
        </div>
      </CardHeader>
      <CardContent>
        <FieldGroup>
          {!isOwner && (
            <Alert>
              <Lock className="size-4" />
              <AlertDescription>Only the agency owner can change the assistant.</AlertDescription>
            </Alert>
          )}
          {!saved.connected && <p className="text-sm text-muted-foreground">Connect your WhatsApp Business number above to use the assistant.</p>}
          {saved.connected && !saved.modelAvailable && (
            <p className="text-sm text-muted-foreground">
              No AI model is available for the assistant yet. Choose your own in <Link href="/settings/ai-model" className="underline">Settings → AI model</Link>.
            </p>
          )}

          <fieldset className="grid gap-2 sm:grid-cols-3" aria-label="How the assistant works">
            {MODES.map((m) => (
              <label
                key={m.id}
                className={cn(
                  'flex cursor-pointer flex-col gap-1 rounded-xl border p-3 text-sm transition-colors',
                  v.mode === m.id ? 'border-violet-400 bg-violet-50 dark:border-violet-700 dark:bg-violet-950/30' : 'hover:bg-muted/50',
                  (disabled || (!canRun && m.id !== 'Off')) && 'cursor-not-allowed opacity-60',
                )}
              >
                <span className="flex items-center gap-2 font-medium">
                  <input
                    type="radio"
                    name="assistant-mode"
                    className="accent-violet-600"
                    checked={v.mode === m.id}
                    disabled={disabled || (!canRun && m.id !== 'Off')}
                    onChange={() => setV({ ...v, mode: m.id })}
                  />
                  {m.title}
                </span>
                <span className="text-xs text-muted-foreground">{m.text}</span>
              </label>
            ))}
          </fieldset>
          {errors.mode && <FieldError errors={[{ message: errors.mode }]} />}

          <Field orientation="horizontal">
            <Switch checked={v.voiceNotesEnabled} disabled={disabled} onCheckedChange={(on) => setV({ ...v, voiceNotesEnabled: on })} aria-label="Understand voice notes" />
            <div className="space-y-0.5">
              <FieldLabel className="flex items-center gap-1.5 font-normal"><Mic className="size-3.5 text-violet-600" /> Understand voice notes</FieldLabel>
              <FieldDescription>Voice notes are written out (Urdu, English or both) so your team and the assistant can read them.</FieldDescription>
            </div>
          </Field>

          <Field data-invalid={!!errors.knowledgeText}>
            <FieldLabel htmlFor="knowledgeText">What the assistant should know</FieldLabel>
            <Textarea
              id="knowledgeText"
              rows={6}
              maxLength={10_000}
              disabled={disabled}
              value={v.knowledgeText}
              placeholder={'How to book: 30% advance, the rest 7 days before departure.\nCancellation: full refund up to 14 days before.\nChildren under 5 travel free.\nPickup: Islamabad (Faizabad) and Lahore (Thokar Niaz Baig).'}
              onChange={(e) => setV({ ...v, knowledgeText: e.target.value })}
            />
            <FieldDescription>
              Booking, payment and cancellation rules, pickup points, FAQs. Tour prices, itineraries and inclusions come from your tours.
            </FieldDescription>
            <FieldError errors={[errors.knowledgeText ? { message: errors.knowledgeText } : undefined]} />
          </Field>

          <div className="space-y-2">
            <p className="flex items-center gap-1.5 text-sm font-medium"><Clock className="size-3.5 text-violet-600" /> Team hours ({saved.timeZone.replaceAll('_', ' ')})</p>
            <div className="flex flex-wrap gap-1">
              {DAYS.map((d, i) => (
                <button
                  key={d}
                  type="button"
                  disabled={disabled}
                  onClick={() => toggleDay(i)}
                  aria-pressed={(v.openDays & (1 << i)) !== 0}
                  className={cn(
                    'rounded-full border px-2.5 py-1 text-xs',
                    (v.openDays & (1 << i)) !== 0 ? 'border-violet-400 bg-violet-100 text-violet-900 dark:bg-violet-400/15 dark:text-violet-200' : 'text-muted-foreground',
                  )}
                >
                  {d}
                </button>
              ))}
            </div>
            <div className="flex flex-wrap items-center gap-3 text-sm">
              <label className="flex items-center gap-2">
                <Checkbox checked={v.allDay} disabled={disabled} onCheckedChange={(on) => setV({ ...v, allDay: on === true })} /> All day
              </label>
              {!v.allDay && (
                <>
                  <Input type="time" className="w-28" aria-label="Opens at" value={v.opensAt} disabled={disabled} onChange={(e) => setV({ ...v, opensAt: e.target.value })} />
                  <span className="text-muted-foreground">to</span>
                  <Input type="time" className="w-28" aria-label="Closes at" value={v.closesAt} disabled={disabled} onChange={(e) => setV({ ...v, closesAt: e.target.value })} />
                </>
              )}
            </div>
            {(errors.opensAt || errors.closesAt || errors.openDays) && <FieldError errors={[{ message: errors.opensAt ?? errors.closesAt ?? errors.openDays }]} />}
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <Field data-invalid={!!errors.handoverMessage}>
              <FieldLabel htmlFor="handoverMessage">When passing to the team</FieldLabel>
              <Textarea id="handoverMessage" rows={2} maxLength={500} disabled={disabled} value={v.handoverMessage} placeholder={saved.defaultHandoverMessage}
                onChange={(e) => setV({ ...v, handoverMessage: e.target.value })} />
              <FieldError errors={[errors.handoverMessage ? { message: errors.handoverMessage } : undefined]} />
            </Field>
            <Field data-invalid={!!errors.afterHoursMessage}>
              <FieldLabel htmlFor="afterHoursMessage">Outside team hours</FieldLabel>
              <Textarea id="afterHoursMessage" rows={2} maxLength={500} disabled={disabled} value={v.afterHoursMessage} placeholder={saved.defaultAfterHoursMessage}
                onChange={(e) => setV({ ...v, afterHoursMessage: e.target.value })} />
              <FieldError errors={[errors.afterHoursMessage ? { message: errors.afterHoursMessage } : undefined]} />
            </Field>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <Field data-invalid={!!errors.maxAiRepliesBeforeHandover}>
              <FieldLabel htmlFor="maxReplies">Pass to the team after</FieldLabel>
              <div className="flex items-center gap-2">
                <Input id="maxReplies" type="number" min={1} max={50} className="w-24" disabled={disabled} value={v.maxAiRepliesBeforeHandover}
                  onChange={(e) => setV({ ...v, maxAiRepliesBeforeHandover: Number(e.target.value) || 1 })} />
                <span className="text-sm text-muted-foreground">assistant replies in a row</span>
              </div>
              <FieldError errors={[errors.maxAiRepliesBeforeHandover ? { message: errors.maxAiRepliesBeforeHandover } : undefined]} />
            </Field>
            <Field orientation="horizontal" className="self-end">
              <Checkbox id="notifyEmail" checked={v.notifyByEmailOnHandover} disabled={disabled} onCheckedChange={(on) => setV({ ...v, notifyByEmailOnHandover: on === true })} />
              <FieldLabel htmlFor="notifyEmail" className="font-normal">Email the owner (or the assigned person) when a chat needs a person</FieldLabel>
            </Field>
          </div>

          {saved.usesOwnModel && <p className="text-xs text-muted-foreground">Uses your own AI model (Settings → AI model). Voice notes always use the built-in one.</p>}

          {isOwner && (
            <Button className="w-fit" onClick={onSave} disabled={update.isPending}>
              <Save className="size-4" /> {update.isPending ? 'Saving…' : 'Save assistant settings'}
            </Button>
          )}
        </FieldGroup>
      </CardContent>
    </Card>
  );
}
