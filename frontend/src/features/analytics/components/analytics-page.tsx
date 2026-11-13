'use client';

import {
  AlertTriangle,
  BarChart3,
  CircleDollarSign,
  Eye,
  Heart,
  Megaphone,
  MousePointerClick,
  RefreshCw,
  Send,
  Table2,
  Trophy,
  Users,
} from 'lucide-react';
import Link from 'next/link';
import { useState } from 'react';
import { toast } from 'sonner';
import { EmptyState } from '@/components/empty-state';
import { KpiTile } from '@/components/kpi-tile';
import { PageHeader } from '@/components/page-header';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { formatMoney } from '@/features/ads/api';
import { FormatBadge } from '@/features/library/components/post-badges';
import { CHANNEL_STYLE, change, formatCount, useAnalytics, useRefreshInsights, type Analytics, type ChannelMetrics } from '../api';
import { TrendChart, type TrendMetric } from './trend-chart';

const RANGES = [7, 30, 90] as const;
const METRICS: { key: TrendMetric; label: string }[] = [
  { key: 'reach', label: 'Reach' },
  { key: 'views', label: 'Views' },
  { key: 'engagements', label: 'Engagements' },
  { key: 'clicks', label: 'Clicks' },
];
const tableDay = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric', timeZone: 'UTC' });

function updatedAgo(iso: string | null) {
  if (!iso) return 'Not synced yet';
  const minutes = Math.round((Date.now() - new Date(iso).getTime()) / 60_000);
  if (minutes < 1) return 'Updated just now';
  if (minutes < 60) return `Updated ${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  return hours < 48 ? `Updated ${hours} h ago` : `Updated ${Math.round(hours / 24)} days ago`;
}

export function AnalyticsPage() {
  const [days, setDays] = useState<(typeof RANGES)[number]>(30);
  const analytics = useAnalytics(days);
  const refresh = useRefreshInsights();
  const data = analytics.data;

  const onRefresh = () =>
    refresh.mutate(undefined, {
      onSuccess: (s) =>
        s.itemsFailed > 0 ? toast.warning(`Updated ${s.itemsSynced} item(s); ${s.itemsFailed} couldn’t be read.`) : toast.success(`Updated ${s.itemsSynced} item(s) from Meta.`),
      onError: (e) => toast.error(errorMessage(e)),
    });

  return (
    <>
      <PageHeader title="Analytics" description="How your published posts and ads are doing on Facebook and Instagram." icon={BarChart3} tone="emerald" />

      {/* Filters: one row, above everything they scope. */}
      <div className="mb-6 flex flex-wrap items-center gap-3">
        <div role="radiogroup" aria-label="Date range" className="inline-flex rounded-lg border bg-card p-0.5">
          {RANGES.map((r) => (
            <button
              key={r}
              type="button"
              role="radio"
              aria-checked={days === r}
              onClick={() => setDays(r)}
              className={cn(
                'rounded-md px-3 py-1 text-sm font-medium transition-colors',
                days === r ? 'bg-primary text-primary-foreground shadow-xs' : 'text-muted-foreground hover:bg-muted hover:text-foreground',
              )}
            >
              Last {r} days
            </button>
          ))}
        </div>
        <div className="ml-auto flex items-center gap-2 text-xs text-muted-foreground">
          <span>{updatedAgo(data?.status.lastFinishedAt ?? null)}</span>
          <Button variant="soft" size="sm" onClick={onRefresh} disabled={refresh.isPending || (data && !data.status.canRefresh)} title={data && !data.status.canRefresh ? 'Refreshed a moment ago' : undefined}>
            <RefreshCw className={refresh.isPending ? 'animate-spin' : undefined} /> {refresh.isPending ? 'Refreshing…' : 'Refresh from Meta'}
          </Button>
        </div>
      </div>

      {analytics.isPending && (
        <div className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
            {Array.from({ length: 5 }, (_, i) => (
              <Skeleton key={i} className="h-20" />
            ))}
          </div>
          <Skeleton className="h-72 w-full" />
        </div>
      )}
      {analytics.isError && (
        <Alert variant="destructive">
          <AlertDescription>{errorMessage(analytics.error)}</AlertDescription>
        </Alert>
      )}
      {data && <Dashboard data={data} loading={analytics.isFetching && analytics.isPlaceholderData} />}
    </>
  );
}

function Dashboard({ data, loading }: { data: Analytics; loading: boolean }) {
  const [metric, setMetric] = useState<TrendMetric>('reach');
  const { totals: t, previousTotals: p } = data;
  const hasData = data.topPosts.length > 0 || data.daily.some((d) => d.reach > 0 || d.views > 0);

  if (!hasData) {
    return (
      <>
        {data.status.lastError && <SyncAlert error={data.status.lastError} />}
        <EmptyState
          icon={BarChart3}
          tone="emerald"
          title="No insights yet"
          description="Numbers appear here once posts are published to a connected Page. They update daily, or when you press Refresh."
          action={
            <Link href="/calendar" className={buttonVariants({ variant: 'soft' })}>
              <Send className="size-4" /> Plan a post
            </Link>
          }
        />
      </>
    );
  }

  const metricLabel = METRICS.find((m) => m.key === metric)!.label;

  return (
    <div className={cn('space-y-6 transition-opacity', loading && 'opacity-60')}>
      {data.status.lastError && <SyncAlert error={data.status.lastError} failed={data.status.itemsFailed} />}

      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <KpiTile icon={Users} tone="violet" label="Reach" hint="Accounts that saw your posts and ads" value={formatCount(t.reach)} change={change(t.reach, p.reach)} />
        <KpiTile icon={Eye} tone="sky" label="Views" hint="Impressions and plays" value={formatCount(t.views)} change={change(t.views, p.views)} />
        <KpiTile icon={Heart} tone="pink" label="Engagements" hint="Reactions, comments, shares and saves" value={formatCount(t.engagements)} change={change(t.engagements, p.engagements)} />
        <KpiTile icon={MousePointerClick} tone="emerald" label="Clicks" value={formatCount(t.clicks)} change={change(t.clicks, p.clicks)} />
        <KpiTile icon={CircleDollarSign} tone="amber" label="Ad spend" value={formatMoney(t.spend, null)} hint={`${data.postsPublished} post(s) published in this period`} />
      </div>

      <Card>
        <CardHeader className="flex flex-row flex-wrap items-start justify-between gap-3">
          <div className="space-y-1">
            <CardTitle>{metricLabel} per day</CardTitle>
            <CardDescription>New activity each day across Facebook, Instagram and ads, last {data.days} days.</CardDescription>
          </div>
          <div role="tablist" aria-label="Metric" className="inline-flex rounded-lg bg-muted p-0.5">
            {METRICS.map((m) => (
              <button
                key={m.key}
                type="button"
                role="tab"
                aria-selected={metric === m.key}
                onClick={() => setMetric(m.key)}
                className={cn('rounded-md px-2.5 py-1 text-xs font-medium', metric === m.key ? 'bg-card text-foreground shadow-xs' : 'text-muted-foreground hover:text-foreground')}
              >
                {m.label}
              </button>
            ))}
          </div>
        </CardHeader>
        <CardContent>
          <TrendChart daily={data.daily} metric={metric} label={metricLabel} />
          <details className="mt-3 text-sm">
            <summary className="inline-flex cursor-pointer list-none items-center gap-1 text-xs font-medium text-muted-foreground hover:text-foreground">
              <Table2 className="size-3.5" aria-hidden="true" /> Show as table
            </summary>
            <div className="mt-2 max-h-72 overflow-auto rounded-lg border">
              <table className="w-full text-xs tabular-nums">
                <thead className="sticky top-0 bg-muted text-muted-foreground">
                  <tr>
                    <th className="px-3 py-1.5 text-left font-medium">Day</th>
                    {METRICS.map((m) => (
                      <th key={m.key} className="px-3 py-1.5 text-right font-medium">
                        {m.label}
                      </th>
                    ))}
                    <th className="px-3 py-1.5 text-right font-medium">Spend</th>
                  </tr>
                </thead>
                <tbody className="divide-y">
                  {[...data.daily].reverse().map((d) => (
                    <tr key={d.date}>
                      <td className="px-3 py-1.5">{tableDay.format(new Date(d.date))}</td>
                      {METRICS.map((m) => (
                        <td key={m.key} className="px-3 py-1.5 text-right">
                          {d[m.key].toLocaleString()}
                        </td>
                      ))}
                      <td className="px-3 py-1.5 text-right">{d.spend.toFixed(2)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </details>
        </CardContent>
      </Card>

      <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
        <ChannelSplit channels={data.channels} />
        <TopPosts data={data} />
      </div>
    </div>
  );
}

function SyncAlert({ error, failed }: { error: string; failed?: number }) {
  return (
    <Alert className="border-amber-300 bg-amber-50 text-amber-950 dark:border-amber-400/30 dark:bg-amber-400/10 dark:text-amber-100">
      <AlertTriangle className="size-4" />
      <AlertDescription className="text-inherit">
        {failed ? `${failed} item(s) couldn’t be read in the last sync. ` : ''}
        {error}
      </AlertDescription>
    </Alert>
  );
}

/** Where reach came from: a tall segmented bar (one whole, split into parts) plus its legend. */
function ChannelSplit({ channels }: { channels: ChannelMetrics[] }) {
  const total = channels.reduce((s, c) => s + c.reach, 0);
  const parts = channels.filter((c) => c.reach > 0);

  return (
    <Card>
      <CardHeader>
        <CardTitle>Reach by channel</CardTitle>
        <CardDescription>Share of this period’s reach.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        {total === 0 ? (
          <p className="text-sm text-muted-foreground">No reach in this period yet.</p>
        ) : (
          <>
            <div className="flex h-7 w-full gap-0.5" role="img" aria-label={parts.map((c) => `${CHANNEL_STYLE[c.channel].label} ${Math.round((c.reach / total) * 100)}%`).join(', ')}>
              {parts.map((c) => {
                const share = c.reach / total;
                return (
                  <div
                    key={c.channel}
                    title={`${CHANNEL_STYLE[c.channel].label}: ${c.reach.toLocaleString()} (${Math.round(share * 100)}%)`}
                    className={cn('flex items-center rounded-sm px-2 text-xs font-semibold', CHANNEL_STYLE[c.channel].bg, c.channel === 'Facebook' ? 'text-white' : 'text-neutral-950')}
                    style={{ width: `${share * 100}%` }}
                  >
                    {share >= 0.12 && `${Math.round(share * 100)}%`}
                  </div>
                );
              })}
            </div>
            <ul className="space-y-2 text-sm">
              {channels.map((c) => (
                <li key={c.channel} className="flex items-center gap-2">
                  <span className={cn('size-2.5 rounded-sm', CHANNEL_STYLE[c.channel].bg)} aria-hidden="true" />
                  <span className="flex-1">{CHANNEL_STYLE[c.channel].label}</span>
                  <span className="font-medium tabular-nums">{c.reach.toLocaleString()}</span>
                  <span className="w-10 text-right text-xs text-muted-foreground tabular-nums">{Math.round((c.reach / total) * 100)}%</span>
                </li>
              ))}
            </ul>
          </>
        )}
      </CardContent>
    </Card>
  );
}

const MEDALS = ['bg-amber-400 text-amber-950', 'bg-slate-300 text-slate-800', 'bg-orange-300 text-orange-950'];

function TopPosts({ data }: { data: Analytics }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <Trophy className="size-4 text-amber-500" aria-hidden="true" /> Top posts
        </CardTitle>
        <CardDescription>By lifetime reach across Facebook, Instagram and ads.</CardDescription>
      </CardHeader>
      <CardContent className="p-0">
        {data.topPosts.length === 0 ? (
          <p className="px-6 pb-6 text-sm text-muted-foreground">Nothing measured yet.</p>
        ) : (
          <ol className="divide-y border-t">
            {data.topPosts.map((post, i) => (
              <li key={post.postId}>
                <Link href={`/library/${post.postId}`} className="flex items-center gap-3 px-6 py-3 hover:bg-muted/50">
                  <span className={cn('flex size-6 shrink-0 items-center justify-center rounded-full text-xs font-bold', MEDALS[i] ?? 'bg-muted text-muted-foreground')}>{i + 1}</span>
                  <span className="h-12 w-10 shrink-0 overflow-hidden rounded-md bg-muted">
                    {post.thumbnailUrl && (
                      // eslint-disable-next-line @next/next/no-img-element -- our own media host or the stock CDN
                      <img src={post.thumbnailUrl} alt="" className="size-full object-cover" />
                    )}
                  </span>
                  <span className="min-w-0 flex-1 space-y-1">
                    <span className="line-clamp-1 text-sm font-medium">{post.headline}</span>
                    <span className="flex flex-wrap items-center gap-1.5">
                      <FormatBadge format={post.format} />
                      {post.channels.map((c) => (
                        <span key={c} className="inline-flex items-center gap-1 text-xs text-muted-foreground">
                          <span className={cn('size-2 rounded-full', CHANNEL_STYLE[c].bg)} aria-hidden="true" />
                          {c === 'Ad' ? <Megaphone className="size-3" aria-label="Paid ad" /> : CHANNEL_STYLE[c].label}
                        </span>
                      ))}
                    </span>
                  </span>
                  <span className="text-right">
                    <span className="block text-sm font-semibold tabular-nums">{formatCount(post.reach)}</span>
                    <span className="block text-xs text-muted-foreground tabular-nums">{formatCount(post.engagements)} eng.</span>
                  </span>
                </Link>
              </li>
            ))}
          </ol>
        )}
      </CardContent>
    </Card>
  );
}
