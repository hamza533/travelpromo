'use client';

import {
  AlertTriangle,
  CalendarClock,
  CircleDollarSign,
  Eye,
  History,
  Megaphone,
  MousePointerClick,
  Pause,
  Pencil,
  Play,
  RefreshCw,
  Rocket,
  ShieldCheck,
  Users,
  type LucideIcon,
  MessageCircle,
} from 'lucide-react';
import Link from 'next/link';
import { useState } from 'react';
import { toast } from 'sonner';
import { EmptyState } from '@/components/empty-state';
import { KpiTile } from '@/components/kpi-tile';
import { PageHeader } from '@/components/page-header';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Dialog, DialogBody, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Field, FieldDescription, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import type { Tone } from '@/lib/tones';
import { FormatBadge } from '@/features/library/components/post-badges';
import { usePermissions } from '@/features/team/api';
import { compact, formatMoney, useAds, useRefreshAd, useSetAdStatus, useUpdateAd, type Ad, type AdChangeAction } from '../api';

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' });
/** End dates are stored as the end of the chosen day in UTC; show that day, not the local spill-over. */
const endFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeZone: 'UTC' });
const dateTimeFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

function statusStyle(status: string): { tone: Tone; label: string; icon: LucideIcon; pulse?: boolean } {
  switch (status) {
    case 'ACTIVE':
      return { tone: 'emerald', label: 'Active', icon: Play, pulse: true };
    case 'PAUSED':
      return { tone: 'gray', label: 'Paused', icon: Pause };
    case 'CAMPAIGN_PAUSED':
      return { tone: 'amber', label: 'Campaign paused', icon: Pause };
    case 'ADSET_PAUSED':
      return { tone: 'amber', label: 'Ad set paused', icon: Pause };
    case 'PENDING_REVIEW':
    case 'IN_PROCESS':
      return { tone: 'sky', label: 'In review', icon: ShieldCheck };
    case 'DISAPPROVED':
    case 'WITH_ISSUES':
      return { tone: 'red', label: status === 'DISAPPROVED' ? 'Disapproved' : 'Has issues', icon: AlertTriangle };
    default:
      return { tone: 'slate', label: status.toLowerCase().replaceAll('_', ' '), icon: Megaphone };
  }
}

const HISTORY_STYLE: Record<AdChangeAction, { tone: Tone; icon: LucideIcon; label: string }> = {
  Activated: { tone: 'emerald', icon: Play, label: 'Activated' },
  Paused: { tone: 'gray', icon: Pause, label: 'Paused' },
  BudgetChanged: { tone: 'amber', icon: CircleDollarSign, label: 'Budget' },
  EndDateChanged: { tone: 'sky', icon: CalendarClock, label: 'End date' },
};

export function AdsPage() {
  const ads = useAds();
  const { canPublish } = usePermissions();
  const [activating, setActivating] = useState<Ad | null>(null);
  const [editing, setEditing] = useState<Ad | null>(null);

  const list = ads.data ?? [];
  const active = list.filter((a) => a.isActive);
  const currency = list.find((a) => a.currency)?.currency ?? null;
  const sameCurrency = list.every((a) => !a.currency || a.currency === currency);

  return (
    <>
      <PageHeader
        title="Ads"
        description="Ads created from your posts. They start paused — nothing is spent until you activate one."
        icon={Megaphone}
        tone="pink"
      />

      {ads.isPending && (
        <div className="space-y-3">
          <Skeleton className="h-20 w-full" />
          <Skeleton className="h-40 w-full" />
        </div>
      )}
      {ads.isError && (
        <Alert variant="destructive">
          <AlertDescription>{errorMessage(ads.error)}</AlertDescription>
        </Alert>
      )}

      {ads.data && list.length === 0 && (
        <EmptyState
          icon={Megaphone}
          tone="pink"
          title="No ads yet"
          description="When you publish a Reel or image post, tick “Also create a paid ad (paused)” to boost it. It shows up here, ready to switch on."
          action={
            <Link href="/library" className={buttonVariants({ variant: 'soft' })}>
              Open the library
            </Link>
          }
        />
      )}

      {list.length > 0 && (
        <>
          <div className="mb-6 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <KpiTile icon={Play} tone="emerald" label="Active ads" value={`${active.length} of ${list.length}`} />
            <KpiTile
              icon={CircleDollarSign}
              tone="amber"
              label="Daily budget, active ads"
              value={sameCurrency ? formatMoney(active.reduce((s, a) => s + a.dailyBudget, 0), currency) : 'Mixed'}
            />
            <KpiTile
              icon={Rocket}
              tone="pink"
              label="Spent, lifetime"
              value={sameCurrency ? formatMoney(list.reduce((s, a) => s + (a.spend ?? 0), 0), currency) : 'Mixed'}
            />
            <KpiTile icon={Users} tone="violet" label="People reached by ads" value={compact.format(list.reduce((s, a) => s + (a.reach ?? 0), 0))} />
          </div>

          <div className="space-y-3">
            {list.map((ad) => (
              <AdCard key={ad.id} ad={ad} canManage={canPublish} onActivate={() => setActivating(ad)} onEdit={() => setEditing(ad)} />
            ))}
          </div>
        </>
      )}

      <ActivateDialog ad={activating} onClose={() => setActivating(null)} />
      <Dialog open={editing !== null} onOpenChange={(o) => !o && setEditing(null)}>
        {editing && <EditAdForm key={editing.id} ad={editing} onClose={() => setEditing(null)} />}
      </Dialog>
    </>
  );
}

function AdCard({ ad, canManage, onActivate, onEdit }: { ad: Ad; canManage: boolean; onActivate: () => void; onEdit: () => void }) {
  const refresh = useRefreshAd();
  const setStatus = useSetAdStatus();
  const style = statusStyle(ad.status);
  // Delivering, or waiting on Meta's review after being switched on: either way, offer Pause.
  const switchedOn = ad.isActive || ad.status === 'PENDING_REVIEW' || ad.status === 'IN_PROCESS';

  const pause = () =>
    setStatus.mutate(
      { id: ad.id, activate: false },
      { onSuccess: () => toast.success('Ad paused. It stops spending within a few minutes.'), onError: (e) => toast.error(errorMessage(e)) },
    );

  return (
    <article className="overflow-hidden rounded-2xl border bg-card">
      <div className="flex flex-col gap-4 p-4 sm:flex-row">
        <Link href={`/library/${ad.postId}`} className="relative block aspect-4/5 w-full shrink-0 overflow-hidden rounded-xl bg-muted sm:w-24">
          {ad.thumbnailUrl ? (
            // eslint-disable-next-line @next/next/no-img-element -- our own media host or the stock CDN
            <img src={ad.thumbnailUrl} alt="" className="size-full object-cover" />
          ) : (
            <span className="flex size-full items-center justify-center text-muted-foreground">
              <Megaphone className="size-6" aria-hidden="true" />
            </span>
          )}
        </Link>

        <div className="min-w-0 flex-1 space-y-3">
          <div className="flex flex-wrap items-start justify-between gap-2">
            <div className="min-w-0 space-y-1">
              <Link href={`/library/${ad.postId}`} className="line-clamp-2 font-semibold hover:underline">
                {ad.postHeadline}
              </Link>
              <div className="flex flex-wrap items-center gap-1.5 text-xs text-muted-foreground">
                <ToneBadge tone={style.tone} icon={style.icon} pulse={style.pulse}>
                  {style.label}
                </ToneBadge>
                <FormatBadge format={ad.format} />
                {ad.goal === 'WhatsAppChats' && (
                  <ToneBadge tone="emerald" icon={MessageCircle}>
                    WhatsApp chats
                  </ToneBadge>
                )}
                <span>· {ad.pageName}</span>
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <Button
                variant="ghost"
                size="icon-sm"
                aria-label="Refresh from Meta"
                title="Refresh from Meta"
                disabled={refresh.isPending}
                onClick={() => refresh.mutate(ad.id, { onError: (e) => toast.error(errorMessage(e)) })}
              >
                <RefreshCw className={refresh.isPending ? 'animate-spin' : undefined} />
              </Button>
              {canManage && ad.isManageable && (
                <>
                  <Button variant="soft" size="sm" onClick={onEdit}>
                    <Pencil /> Budget & dates
                  </Button>
                  {switchedOn ? (
                    <Button variant="outline" size="sm" onClick={pause} disabled={setStatus.isPending}>
                      <Pause /> {setStatus.isPending ? 'Pausing…' : 'Pause'}
                    </Button>
                  ) : (
                    <Button size="sm" onClick={onActivate} className="bg-emerald-600 text-white hover:bg-emerald-700">
                      <Play /> Activate
                    </Button>
                  )}
                </>
              )}
              {canManage && !ad.isManageable && (
                <Button variant="soft" size="sm" disabled={refresh.isPending} onClick={() => refresh.mutate(ad.id, { onError: (e) => toast.error(errorMessage(e)) })}>
                  <RefreshCw /> Load from Meta
                </Button>
              )}
            </div>
          </div>

          <dl className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-6">
            <Stat icon={CircleDollarSign} tone="amber" label="Daily budget" value={formatMoney(ad.dailyBudget, ad.currency)} />
            <Stat icon={CalendarClock} tone="sky" label="Ends" value={ad.endTime ? endFormat.format(new Date(ad.endTime)) : 'No end date'} />
            <Stat icon={Rocket} tone="pink" label="Spent" value={formatMoney(ad.spend ?? 0, ad.currency)} />
            <Stat icon={Users} tone="violet" label="Reach" value={ad.reach === null ? '—' : compact.format(ad.reach)} />
            <Stat icon={Eye} tone="teal" label="Impressions" value={ad.views === null ? '—' : compact.format(ad.views)} />
            <Stat icon={MousePointerClick} tone="emerald" label="Clicks" value={ad.clicks === null ? '—' : compact.format(ad.clicks)} />
          </dl>

          {ad.lastError && (
            <p className="flex items-start gap-1.5 rounded-lg bg-red-50 px-2.5 py-1.5 text-xs text-red-800 dark:bg-red-400/10 dark:text-red-300">
              <AlertTriangle className="mt-0.5 size-3.5 shrink-0" aria-hidden="true" /> {ad.lastError}
            </p>
          )}

          <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
            <span>
              Created {dateFormat.format(new Date(ad.createdAt))}
              {ad.lastSyncedAt ? ` · synced ${dateTimeFormat.format(new Date(ad.lastSyncedAt))}` : ' · not synced yet'}
            </span>
            {ad.history.length > 0 && <HistoryList ad={ad} />}
          </div>
        </div>
      </div>
    </article>
  );
}

function Stat({ icon: Icon, tone, label, value }: { icon: LucideIcon; tone: Tone; label: string; value: string }) {
  return (
    <div className="rounded-xl bg-muted/50 px-3 py-2">
      <dt className="flex items-center gap-1 text-[11px] text-muted-foreground">
        <Icon className={`size-3 ${toneText(tone)}`} aria-hidden="true" /> {label}
      </dt>
      <dd className="truncate text-sm font-semibold tabular-nums">{value}</dd>
    </div>
  );
}

const TONE_TEXT: Partial<Record<Tone, string>> = {
  amber: 'text-amber-500',
  sky: 'text-sky-500',
  pink: 'text-pink-500',
  violet: 'text-violet-500',
  teal: 'text-teal-500',
  emerald: 'text-emerald-500',
};
const toneText = (tone: Tone) => TONE_TEXT[tone] ?? 'text-muted-foreground';

function HistoryList({ ad }: { ad: Ad }) {
  return (
    <details className="group w-full sm:w-auto">
      <summary className="flex cursor-pointer list-none items-center gap-1 font-medium text-foreground/80 hover:text-foreground">
        <History className="size-3.5" aria-hidden="true" /> {ad.history.length} change{ad.history.length === 1 ? '' : 's'}
      </summary>
      <ol className="mt-2 space-y-1.5">
        {ad.history.map((change, i) => {
          const s = HISTORY_STYLE[change.action];
          return (
            <li key={i} className="flex flex-wrap items-center gap-1.5">
              <ToneBadge tone={s.tone} icon={s.icon}>
                {s.label}
              </ToneBadge>
              <span className="text-foreground">{change.detail}</span>
              <span>
                · {change.by}, {dateTimeFormat.format(new Date(change.at))}
              </span>
            </li>
          );
        })}
      </ol>
    </details>
  );
}

/** Switching an ad on spends real money, so it needs an explicit tick before the button works. */
function ActivateDialog({ ad, onClose }: { ad: Ad | null; onClose: () => void }) {
  return (
    <Dialog open={ad !== null} onOpenChange={(o) => !o && onClose()}>
      {ad && <ActivateForm key={ad.id} ad={ad} onClose={onClose} />}
    </Dialog>
  );
}

function ActivateForm({ ad, onClose }: { ad: Ad; onClose: () => void }) {
  const setStatus = useSetAdStatus();
  const [confirmed, setConfirmed] = useState(false);
  const budget = formatMoney(ad.dailyBudget, ad.currency);

  const activate = () =>
    setStatus.mutate(
      { id: ad.id, activate: true },
      {
        onSuccess: () => (toast.success('Ad activated. Meta reviews it before it starts delivering.'), onClose()),
        onError: (e) => toast.error(errorMessage(e)),
      },
    );

  return (
    <DialogContent className="sm:max-w-md">
      <DialogHeader>
        <DialogTitle className="flex items-center gap-2">
          <Play className="size-4 text-emerald-600" /> Activate this ad?
        </DialogTitle>
        <DialogDescription>
          “{ad.postHeadline}” on {ad.pageName}. Its campaign, ad set and ad are switched on in your Meta ad account.
        </DialogDescription>
      </DialogHeader>
      <DialogBody>

      <div className="space-y-3">
        <div className="flex items-center gap-3 rounded-xl bg-amber-50 p-3 text-sm text-amber-950 dark:bg-amber-400/10 dark:text-amber-200">
          <CircleDollarSign className="size-5 shrink-0" aria-hidden="true" />
          <p>
            It starts spending up to <strong>{budget} per day</strong>
            {ad.endTime ? ` until ${endFormat.format(new Date(ad.endTime))}` : ' with no end date'}. You can pause it at any time.
          </p>
        </div>
        <label className="flex cursor-pointer items-start gap-2 text-sm">
          <Checkbox checked={confirmed} onCheckedChange={(v) => setConfirmed(v === true)} className="mt-0.5" />
          <span>I understand this ad will spend money from the connected ad account.</span>
        </label>
      </div>

      </DialogBody>

      <DialogFooter>
        <Button variant="ghost" onClick={onClose}>
          Cancel
        </Button>
        <Button onClick={activate} disabled={!confirmed || setStatus.isPending} className="bg-emerald-600 text-white hover:bg-emerald-700">
          <Play className="size-4" /> {setStatus.isPending ? 'Activating…' : `Activate (${budget}/day)`}
        </Button>
      </DialogFooter>
    </DialogContent>
  );
}

const toDateInput = (iso: string | null) => (iso ? iso.slice(0, 10) : '');
const tomorrow = () => {
  const d = new Date();
  d.setDate(d.getDate() + 1);
  return d.toISOString().slice(0, 10);
};

function EditAdForm({ ad, onClose }: { ad: Ad; onClose: () => void }) {
  const update = useUpdateAd();
  const [budget, setBudget] = useState(String(ad.dailyBudget));
  const [endDate, setEndDate] = useState(toDateInput(ad.endTime));
  const [noEnd, setNoEnd] = useState(ad.endTime === null);

  const budgetValue = Number(budget);
  const budgetValid = budget.trim() !== '' && Number.isFinite(budgetValue) && budgetValue > 0 && budgetValue <= 1_000_000;
  const endValid = noEnd || endDate >= tomorrow();
  const budgetChanged = budgetValid && budgetValue !== ad.dailyBudget;
  const endChanged = noEnd ? ad.endTime !== null : endDate !== toDateInput(ad.endTime);

  const onSave = () =>
    update.mutate(
      {
        id: ad.id,
        dailyBudget: budgetChanged ? budgetValue : undefined,
        endDate: !noEnd && endChanged ? endDate : undefined,
        clearEndDate: noEnd && endChanged,
      },
      { onSuccess: () => (toast.success('Ad updated in Meta.'), onClose()), onError: (e) => toast.error(errorMessage(e)) },
    );

  return (
    <DialogContent className="sm:max-w-md">
      <DialogHeader>
        <DialogTitle>Budget & dates</DialogTitle>
        <DialogDescription>Changes go straight to the ad set in Meta and are recorded in the ad’s history.</DialogDescription>
      </DialogHeader>
      <DialogBody>

      <div className="space-y-4">
        <Field>
          <FieldLabel htmlFor="ad-budget">Daily budget{ad.currency ? ` (${ad.currency})` : ''}</FieldLabel>
          <Input id="ad-budget" type="number" inputMode="decimal" min={1} step="0.5" value={budget} onChange={(e) => setBudget(e.target.value)} aria-invalid={!budgetValid} />
          <FieldDescription>{ad.isActive ? 'The ad is live: a new budget applies from now.' : 'Applies when the ad is activated.'}</FieldDescription>
        </Field>

        <Field>
          <FieldLabel htmlFor="ad-end">End date</FieldLabel>
          <Input id="ad-end" type="date" min={tomorrow()} value={endDate} disabled={noEnd} onChange={(e) => setEndDate(e.target.value)} aria-invalid={!endValid} />
          <label className="flex cursor-pointer items-center gap-2 text-sm">
            <Checkbox checked={noEnd} onCheckedChange={(v) => setNoEnd(v === true)} /> Run until I pause it
          </label>
          {!endValid && <p className="text-xs text-destructive">Pick a date from tomorrow on.</p>}
        </Field>
      </div>

      </DialogBody>

      <DialogFooter>
        <Button variant="ghost" onClick={onClose}>
          Cancel
        </Button>
        <Button onClick={onSave} disabled={update.isPending || !budgetValid || !endValid || (!budgetChanged && !endChanged)}>
          {update.isPending ? 'Saving…' : 'Save changes'}
        </Button>
      </DialogFooter>
    </DialogContent>
  );
}
