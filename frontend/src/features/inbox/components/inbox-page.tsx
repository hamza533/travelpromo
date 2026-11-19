'use client';

import {
  ArrowLeft,
  Bot,
  Check,
  CheckCheck,
  Clock,
  Hand,
  Inbox,
  Link2,
  Loader2,
  Lock,
  Megaphone,
  MessageCircle,
  Search,
  Send,
  Sparkles,
  TriangleAlert,
  UserRound,
  X,
} from 'lucide-react';
import Link from 'next/link';
import { useEffect, useRef, useState } from 'react';
import { toast } from 'sonner';
import { EmptyState } from '@/components/empty-state';
import { PageHeader } from '@/components/page-header';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { Textarea } from '@/components/ui/textarea';
import { errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { usePermissions } from '@/features/team/api';
import {
  useConversation,
  useConversations,
  useDiscardSuggestion,
  useInboxSummary,
  useMarkRead,
  useSendFollowUp,
  useSendReply,
  useSendSuggestion,
  useSetAiPaused,
  type ConversationDetail,
  type ConversationSummary,
  type InboxFilter,
  type InboxMessage,
} from '../api';
import { LeadPanel } from './lead-panel';
import { useFollowUps } from '@/features/whatsapp/api';
import { usdPrice } from '@/features/whatsapp/components/follow-ups-card';

const FILTERS: { id: InboxFilter; label: string }[] = [
  { id: 'All', label: 'Open' },
  { id: 'NeedsReply', label: 'Needs reply' },
  { id: 'Unread', label: 'Unread' },
  { id: 'Mine', label: 'Mine' },
  { id: 'Closed', label: 'Closed' },
];

const time = new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit' });
const day = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric' });
const when = (iso: string) => {
  const d = new Date(iso);
  return d.toDateString() === new Date().toDateString() ? time.format(d) : day.format(d);
};

/** WhatsApp chats with customers, answered by the team (and the AI assistant when it's on). */
export function InboxPage() {
  const summary = useInboxSummary();
  const [filter, setFilter] = useState<InboxFilter>('All');
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState<string | null>(null);
  const list = useConversations(filter, search.trim());

  if (summary.data && !summary.data.connected && list.data?.length === 0) {
    return (
      <>
        <PageHeader title="Inbox" description="WhatsApp chats with your customers." icon={MessageCircle} tone="emerald" />
        <EmptyState
          icon={MessageCircle}
          tone="emerald"
          title="Connect WhatsApp to start"
          description="Once your WhatsApp Business number is connected, customer chats arrive here with the tour and ad they came from."
          action={
            <Link href="/settings/whatsapp" className={buttonVariants({ variant: 'ai' })}>
              Go to Settings → WhatsApp
            </Link>
          }
        />
      </>
    );
  }

  return (
    <>
      <PageHeader
        title="Inbox"
        description="WhatsApp chats with your customers."
        icon={MessageCircle}
        tone="emerald"
        actions={
          summary.data && (
            <div className="flex gap-2">
              {summary.data.needsReply > 0 && <ToneBadge tone="coral" icon={Hand}>{summary.data.needsReply} need a reply</ToneBadge>}
              {!summary.data.connected && <ToneBadge tone="amber" icon={TriangleAlert}>WhatsApp disconnected</ToneBadge>}
            </div>
          )
        }
      />
      <div className="grid h-[calc(100dvh-13rem)] min-h-[32rem] gap-4 lg:grid-cols-[19rem_1fr] xl:grid-cols-[19rem_1fr_18rem]">
        <section className={cn('flex min-h-0 flex-col rounded-2xl border bg-card', selected && 'hidden lg:flex')} aria-label="Chats">
          <div className="space-y-2 border-b p-3">
            <div className="relative">
              <Search className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Search name, number or message" className="pl-8" />
            </div>
            <div className="flex flex-wrap gap-1">
              {FILTERS.map((f) => (
                <button
                  key={f.id}
                  type="button"
                  onClick={() => setFilter(f.id)}
                  className={cn(
                    'rounded-full px-2.5 py-1 text-xs text-muted-foreground transition-colors hover:bg-muted',
                    filter === f.id && 'bg-emerald-100 font-medium text-emerald-800 dark:bg-emerald-400/15 dark:text-emerald-300',
                  )}
                >
                  {f.label}
                </button>
              ))}
            </div>
          </div>
          <div className="min-h-0 flex-1 overflow-y-auto">
            {list.isPending ? (
              <div className="space-y-2 p-3">
                {[0, 1, 2].map((i) => <Skeleton key={i} className="h-16 w-full" />)}
              </div>
            ) : list.isError ? (
              <p className="p-4 text-sm text-destructive">{errorMessage(list.error)}</p>
            ) : list.data.length === 0 ? (
              <p className="p-6 text-center text-sm text-muted-foreground">No chats here.</p>
            ) : (
              <ul>
                {list.data.map((c) => (
                  <ConversationRow key={c.id} c={c} active={c.id === selected} onSelect={() => setSelected(c.id)} />
                ))}
              </ul>
            )}
          </div>
        </section>

        {selected ? (
          <Thread key={selected} id={selected} onBack={() => setSelected(null)} />
        ) : (
          <div className="hidden items-center justify-center rounded-2xl border border-dashed text-sm text-muted-foreground lg:flex">
            <Inbox className="mr-2 size-4" /> Pick a chat
          </div>
        )}
      </div>
    </>
  );
}

function SourceBadge({ c }: { c: Pick<ConversationSummary, 'source' | 'tourTitle'> }) {
  if (c.source === 'Ad') return <ToneBadge tone="pink" icon={Megaphone}>{c.tourTitle ? `Ad · ${c.tourTitle}` : 'From an ad'}</ToneBadge>;
  if (c.source === 'Link') return <ToneBadge tone="teal" icon={Link2}>{c.tourTitle ?? 'Chat link'}</ToneBadge>;
  return null;
}

function ConversationRow({ c, active, onSelect }: { c: ConversationSummary; active: boolean; onSelect: () => void }) {
  return (
    <li>
      <button
        type="button"
        onClick={onSelect}
        className={cn('flex w-full gap-3 border-b px-3 py-2.5 text-left transition-colors hover:bg-muted/60', active && 'bg-emerald-50 dark:bg-emerald-950/30')}
      >
        <span className="mt-0.5 flex size-9 shrink-0 items-center justify-center rounded-full bg-emerald-100 text-sm font-semibold text-emerald-800 dark:bg-emerald-400/15 dark:text-emerald-300">
          {c.displayName.replace('+', '').slice(0, 1).toUpperCase()}
        </span>
        <span className="min-w-0 flex-1 space-y-1">
          <span className="flex items-center justify-between gap-2">
            <span className={cn('truncate text-sm', c.unreadCount > 0 && 'font-semibold')}>{c.displayName}</span>
            <span className="shrink-0 text-[11px] text-muted-foreground">{when(c.lastMessageAt)}</span>
          </span>
          <span className="flex items-center gap-1.5">
            <span className="line-clamp-1 flex-1 text-xs text-muted-foreground">{c.lastMessagePreview ?? ' '}</span>
            {c.unreadCount > 0 && (
              <span className="rounded-full bg-emerald-500 px-1.5 text-[10px] font-semibold text-white">{c.unreadCount}</span>
            )}
          </span>
          <span className="flex flex-wrap gap-1">
            {c.status === 'NeedsReply' && <ToneBadge tone="coral" icon={Hand}>Needs reply</ToneBadge>}
            {c.hasSuggestion && <ToneBadge tone="violet" icon={Sparkles}>Draft ready</ToneBadge>}
            <SourceBadge c={c} />
          </span>
        </span>
      </button>
    </li>
  );
}

function Ticks({ m }: { m: InboxMessage }) {
  if (m.direction !== 'Outbound') return null;
  if (m.status === 'Pending') return <Clock className="size-3" aria-label="Sending" />;
  if (m.status === 'Failed') return <TriangleAlert className="size-3 text-red-500" aria-label="Not delivered" />;
  if (m.status === 'Sent') return <Check className="size-3" aria-label="Sent" />;
  if (m.status === 'Delivered') return <CheckCheck className="size-3" aria-label="Delivered" />;
  if (m.status === 'Read') return <CheckCheck className="size-3 text-sky-500" aria-label="Read" />;
  return null;
}

const AUTHOR_LABEL: Record<string, string> = { Assistant: 'AI assistant', PhoneApp: 'Phone app', System: 'System' };

function Bubble({ m }: { m: InboxMessage }) {
  const outbound = m.direction === 'Outbound';
  const label = m.author === 'Staff' ? m.authorName : AUTHOR_LABEL[m.author];
  return (
    <div className={cn('flex', outbound ? 'justify-end' : 'justify-start')}>
      <div
        className={cn(
          'max-w-[80%] space-y-1 rounded-2xl px-3 py-2 text-sm shadow-xs',
          outbound
            ? m.author === 'Assistant'
              ? 'rounded-br-md bg-violet-100 text-violet-950 dark:bg-violet-400/15 dark:text-violet-100'
              : 'rounded-br-md bg-emerald-100 text-emerald-950 dark:bg-emerald-400/15 dark:text-emerald-50'
            : 'rounded-bl-md bg-muted',
        )}
      >
        {outbound && label && <p className="text-[11px] font-medium opacity-70">{label}</p>}
        {m.type === 'audio' && m.mediaUrl && <audio controls src={`/api/backend${m.mediaUrl}`} className="h-9 max-w-full" />}
        {m.type === 'image' && m.mediaUrl && (
          // eslint-disable-next-line @next/next/no-img-element -- customer photos come from our own storage
          <img src={`/api/backend${m.mediaUrl}`} alt="" className="max-h-60 rounded-lg" />
        )}
        {m.text && <p className="break-words whitespace-pre-wrap">{m.text}</p>}
        {m.transcript && (
          <p className="text-xs italic opacity-80">
            <span className="not-italic">🎤</span> “{m.transcript}”
          </p>
        )}
        {!m.text && !m.transcript && !m.mediaUrl && <p className="text-xs italic opacity-70">{m.type === 'audio' ? 'Voice note' : `${m.type} message`}</p>}
        <p className="flex items-center justify-end gap-1 text-[10px] opacity-60">
          {time.format(new Date(m.sentAt))} <Ticks m={m} />
        </p>
        {m.status === 'Failed' && m.error && <p className="text-xs text-red-600 dark:text-red-400">{m.error}</p>}
      </div>
    </div>
  );
}

function Thread({ id, onBack }: { id: string; onBack: () => void }) {
  const detail = useConversation(id);
  const markRead = useMarkRead();
  const { canEdit } = usePermissions();
  const bottom = useRef<HTMLDivElement>(null);
  const unread = detail.data?.conversation.unreadCount ?? 0;
  const count = detail.data?.messages.length ?? 0;

  useEffect(() => {
    if (unread > 0) markRead.mutate(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- once per new unread batch
  }, [id, unread]);
  useEffect(() => {
    // Braces matter: newer browsers return a promise from scrollIntoView, which an effect must not return.
    bottom.current?.scrollIntoView({ block: 'end' });
  }, [count]);

  if (detail.isPending) return <Skeleton className="h-full w-full rounded-2xl" />;
  if (detail.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(detail.error)}</AlertDescription>
      </Alert>
    );
  }
  const d = detail.data;
  const c = d.conversation;
  const messages = d.messages.filter((m) => m.status !== 'Suggested');
  const suggestion = d.messages.findLast((m) => m.status === 'Suggested');

  return (
    <>
      <section className="flex min-h-0 flex-col rounded-2xl border bg-card" aria-label={`Chat with ${c.displayName}`}>
        <ThreadHeader d={d} canEdit={canEdit} onBack={onBack} />
        <div className="min-h-0 flex-1 space-y-2 overflow-y-auto bg-[radial-gradient(circle_at_1px_1px,var(--color-muted)_1px,transparent_0)] bg-size-[18px_18px] p-4">
          {messages.map((m) => <Bubble key={m.id} m={m} />)}
          <div ref={bottom} />
        </div>
        {suggestion && canEdit && <SuggestionBar key={suggestion.id} conversationId={id} message={suggestion} disabled={!c.windowOpen || c.optedOut} />}
        <Composer d={d} canEdit={canEdit} />
      </section>
      <LeadPanel d={d} canEdit={canEdit} className="hidden xl:flex" />
    </>
  );
}

function ThreadHeader({ d, canEdit, onBack }: { d: ConversationDetail; canEdit: boolean; onBack: () => void }) {
  const c = d.conversation;
  const ai = useSetAiPaused(c.id);
  const toggleAi = () =>
    ai.mutate(!c.aiPaused, {
      onSuccess: () => toast.success(c.aiPaused ? 'Handed back to the AI assistant.' : 'You took over this chat. The AI assistant stays quiet here.'),
      onError: (e) => toast.error(errorMessage(e)),
    });

  return (
    <header className="flex flex-wrap items-center gap-3 border-b p-3">
      <Button variant="ghost" size="icon-sm" className="lg:hidden" aria-label="Back to chats" onClick={onBack}>
        <ArrowLeft className="size-4" />
      </Button>
      <div className="min-w-0 flex-1">
        <p className="truncate font-semibold">{c.displayName}</p>
        <p className="flex flex-wrap items-center gap-1.5 text-xs text-muted-foreground">
          {c.phone && c.phone !== c.displayName && <span>{c.phone}</span>}
          <SourceBadge c={c} />
          {c.optedOut && <ToneBadge tone="red" icon={X}>Asked not to be messaged</ToneBadge>}
        </p>
      </div>
      <div className="flex items-center gap-2">
        {c.aiPaused ? (
          <ToneBadge tone="amber" icon={UserRound}>{d.handoverReason ? 'Handed over' : 'Team is replying'}</ToneBadge>
        ) : (
          <ToneBadge tone="violet" icon={Bot}>AI on</ToneBadge>
        )}
        {canEdit && (
          <Button size="sm" variant="outline" disabled={ai.isPending} onClick={toggleAi} title={d.aiPausedReason ?? undefined}>
            {c.aiPaused ? <Bot className="size-4" /> : <Hand className="size-4" />} {c.aiPaused ? 'Hand back to AI' : 'Take over'}
          </Button>
        )}
      </div>
      {d.handoverReason && (
        <p className="w-full rounded-lg bg-amber-50 px-2.5 py-1.5 text-xs text-amber-900 dark:bg-amber-400/10 dark:text-amber-200">
          The assistant passed this chat to the team: {d.handoverReason}
        </p>
      )}
    </header>
  );
}

function SuggestionBar({ conversationId, message, disabled }: { conversationId: string; message: InboxMessage; disabled: boolean }) {
  const [text, setText] = useState(message.text ?? '');
  const send = useSendSuggestion(conversationId);
  const discard = useDiscardSuggestion(conversationId);
  const busy = send.isPending || discard.isPending;

  return (
    <div className="space-y-2 border-t border-dashed border-violet-300 bg-violet-50/70 p-3 dark:border-violet-800 dark:bg-violet-950/20">
      <p className="flex items-center gap-1.5 text-xs font-medium text-violet-800 dark:text-violet-300">
        <Sparkles className="size-3.5" /> Suggested reply. Check it, edit if needed, then send.
      </p>
      <Textarea rows={3} value={text} onChange={(e) => setText(e.target.value)} disabled={busy} aria-label="Suggested reply" />
      <div className="flex flex-wrap gap-2">
        <Button
          size="sm"
          variant="ai"
          disabled={busy || disabled || !text.trim()}
          onClick={() =>
            send.mutate(
              { messageId: message.id, text: text.trim() === (message.text ?? '') ? null : text.trim() },
              { onSuccess: (d) => (d.messages.find((m) => m.id === message.id)?.status === 'Failed' ? toast.error('The reply wasn’t delivered.') : toast.success('Sent.')), onError: (e) => toast.error(errorMessage(e)) },
            )
          }
        >
          {send.isPending ? <Loader2 className="size-4 animate-spin" /> : <Send className="size-4" />} Send
        </Button>
        <Button size="sm" variant="ghost" disabled={busy} onClick={() => discard.mutate(message.id, { onError: (e) => toast.error(errorMessage(e)) })}>
          <X className="size-4" /> Discard
        </Button>
      </div>
    </div>
  );
}

/** After 24 hours of silence: only an approved follow-up may go out, to customers who agreed to updates. */
function FollowUpBar({ d }: { d: ConversationDetail }) {
  const followUps = useFollowUps();
  const send = useSendFollowUp(d.conversation.id);
  const [purpose, setPurpose] = useState<'StillInterested' | 'EnquiryUpdate' | null>(null);
  const [update, setUpdate] = useState('');
  const f = followUps.data;
  const approved = f?.templates.filter((t) => t.status === 'Approved') ?? [];
  const note = 'More than 24 hours have passed since the customer’s last message, so WhatsApp only allows an approved follow-up.';

  if (!f?.enabled || approved.length === 0) {
    return (
      <p className="border-t p-3 text-xs text-muted-foreground">
        {note} {f?.enabled ? 'Your follow-ups are still waiting for Meta’s approval.' : 'Turn on follow-ups in Settings → WhatsApp to send one.'}
      </p>
    );
  }
  if (!d.followUpOptIn) {
    return <p className="border-t p-3 text-xs text-muted-foreground">{note} This customer hasn’t agreed to receive updates yet (tick it in the lead details once they have).</p>;
  }

  const chosen = approved.find((t) => t.purpose === purpose);
  const price = chosen ? usdPrice(chosen.category === 'Marketing' ? f.rates.marketing : f.rates.utility) : null;
  const onSend = () => {
    if (!chosen) return;
    if (!window.confirm(`Send this follow-up? Meta charges your WhatsApp account for it${price ? ` (${price})` : ''}.`)) return;
    send.mutate(
      { purpose: chosen.purpose, updateText: chosen.purpose === 'EnquiryUpdate' ? update.trim() : undefined },
      {
        onSuccess: (detail) => {
          const last = detail.messages.at(-1);
          if (last?.status === 'Failed') toast.error(last.error ?? 'The follow-up wasn’t delivered.');
          else {
            toast.success('Follow-up sent.');
            setPurpose(null);
            setUpdate('');
          }
        },
        onError: (e) => toast.error(errorMessage(e)),
      },
    );
  };

  return (
    <div className="space-y-2 border-t bg-amber-50/60 p-3 dark:bg-amber-950/10">
      <p className="text-xs text-muted-foreground">{note}</p>
      <div className="flex flex-wrap gap-2">
        {approved.map((t) => (
          <Button key={t.id} size="sm" variant={purpose === t.purpose ? 'default' : 'outline'} onClick={() => setPurpose(t.purpose)}>
            {t.purpose === 'StillInterested' ? '“Still interested?”' : 'Enquiry update'}
          </Button>
        ))}
      </div>
      {chosen && (
        <div className="space-y-2">
          <p className="rounded-lg bg-background p-2 text-sm">{chosen.body}</p>
          {chosen.purpose === 'EnquiryUpdate' && (
            <Input value={update} maxLength={500} placeholder="Your update, e.g. seats are confirmed for 5 June" onChange={(e) => setUpdate(e.target.value)} aria-label="Your update" />
          )}
          <div className="flex flex-wrap items-center gap-2">
            <Button size="sm" variant="ai" disabled={send.isPending || (chosen.purpose === 'EnquiryUpdate' && !update.trim())} onClick={onSend}>
              {send.isPending ? <Loader2 className="size-4 animate-spin" /> : <Send className="size-4" />} Send follow-up
            </Button>
            <span className="text-xs text-muted-foreground">
              {price ? `Meta charges ${price} for this message.` : 'Meta charges your WhatsApp account for this message.'}{' '}
              <a href={f.rates.rateCardUrl} target="_blank" rel="noreferrer" className="underline">Prices</a>
            </span>
          </div>
        </div>
      )}
    </div>
  );
}

function Composer({ d, canEdit }: { d: ConversationDetail; canEdit: boolean }) {
  const c = d.conversation;
  const [text, setText] = useState('');
  const send = useSendReply(c.id);
  const closesAt = c.windowOpen && c.windowClosesAt ? new Date(c.windowClosesAt) : null;

  if (!canEdit) {
    return (
      <p className="flex items-center gap-1.5 border-t p-3 text-xs text-muted-foreground">
        <Lock className="size-3.5" /> Reviewers can read chats; Editors and the Owner reply.
      </p>
    );
  }
  if (c.optedOut) {
    return <p className="border-t p-3 text-xs text-muted-foreground">This customer asked not to be messaged. If they write “START”, you can reply again.</p>;
  }
  if (!c.windowOpen) return <FollowUpBar d={d} />;

  const onSend = () => {
    const body = text.trim();
    if (!body) return;
    send.mutate(body, {
      onSuccess: (detail) => {
        const last = detail.messages.at(-1);
        if (last?.status === 'Failed') toast.error(last.error ?? 'The reply wasn’t delivered.');
        else setText('');
      },
      onError: (e) => toast.error(errorMessage(e)),
    });
  };

  return (
    <div className="space-y-1.5 border-t p-3">
      {closesAt && (
        <p className="text-[11px] text-muted-foreground">
          You can reply freely until {day.format(closesAt)}, {time.format(closesAt)}.
        </p>
      )}
      <div className="flex items-end gap-2">
        <Textarea
          rows={2}
          value={text}
          placeholder="Write a reply…"
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && !e.shiftKey) {
              e.preventDefault();
              onSend();
            }
          }}
          disabled={send.isPending}
          aria-label="Reply"
          className="min-h-11 resize-none"
        />
        <Button size="icon" aria-label="Send reply" disabled={send.isPending || !text.trim()} onClick={onSend}>
          {send.isPending ? <Loader2 className="size-4 animate-spin" /> : <Send className="size-4" />}
        </Button>
      </div>
      {!c.aiPaused && <p className="text-[11px] text-muted-foreground">Sending a reply yourself pauses the AI assistant in this chat.</p>}
    </div>
  );
}
