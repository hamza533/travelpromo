'use client';

import { BarChart3, Megaphone } from 'lucide-react';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/utils';
import { formatMoney } from '@/features/ads/api';
import { CHANNEL_STYLE, formatCount, usePostInsights } from '../api';

const asOfFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeZone: 'UTC' });
const show = (v: number | null) => (v === null ? '—' : formatCount(v));

/** Latest lifetime numbers for one post, per channel it went out on. */
export function PostInsights({ postId }: { postId: string }) {
  const insights = usePostInsights(postId);

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <BarChart3 className="size-4 text-emerald-500" aria-hidden="true" /> Performance
        </CardTitle>
        <CardDescription>Lifetime numbers from Meta, updated daily.</CardDescription>
      </CardHeader>
      <CardContent>
        {insights.isPending && <Skeleton className="h-20 w-full" />}
        {insights.data?.length === 0 && <p className="text-sm text-muted-foreground">No numbers yet — they appear within a day of publishing.</p>}
        {insights.data && insights.data.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead className="text-xs text-muted-foreground">
                <tr>
                  <th className="pb-2 text-left font-medium">Channel</th>
                  <th className="pb-2 text-right font-medium">Reach</th>
                  <th className="pb-2 text-right font-medium">Views</th>
                  <th className="pb-2 text-right font-medium">Engagements</th>
                  <th className="pb-2 text-right font-medium">Clicks</th>
                  <th className="pb-2 text-right font-medium">Spend</th>
                </tr>
              </thead>
              <tbody className="divide-y tabular-nums">
                {insights.data.map((row) => (
                  <tr key={`${row.publicationId}-${row.channel}`}>
                    <td className="py-2">
                      <span className="flex items-center gap-2">
                        <span className={cn('size-2.5 rounded-sm', CHANNEL_STYLE[row.channel].bg)} aria-hidden="true" />
                        <span>
                          <span className="flex items-center gap-1 font-medium">
                            {row.channel === 'Ad' && <Megaphone className="size-3.5" aria-hidden="true" />}
                            {CHANNEL_STYLE[row.channel].label}
                          </span>
                          <span className="block text-xs text-muted-foreground">
                            {row.pageName} · as of {asOfFormat.format(new Date(row.asOf))}
                          </span>
                        </span>
                      </span>
                    </td>
                    <td className="py-2 text-right font-semibold">{show(row.reach)}</td>
                    <td className="py-2 text-right">{show(row.views)}</td>
                    <td className="py-2 text-right">{show(row.engagements)}</td>
                    <td className="py-2 text-right">{show(row.clicks)}</td>
                    <td className="py-2 text-right">{row.channel === 'Ad' ? formatMoney(row.spend ?? 0, null) : '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
