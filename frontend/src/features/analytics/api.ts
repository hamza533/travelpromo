'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import type { PostFormat } from '@/features/library/types';

export type InsightChannel = 'Facebook' | 'Instagram' | 'Ad';

export type InsightsStatus = {
  lastFinishedAt: string | null;
  itemsSynced: number;
  itemsFailed: number;
  lastError: string | null;
  canRefresh: boolean;
  metaConfigured: boolean;
};

export type MetricTotals = { reach: number; views: number; videoPlays: number; engagements: number; clicks: number; spend: number };
export type DailyMetrics = { date: string; reach: number; views: number; engagements: number; clicks: number; spend: number };
export type ChannelMetrics = { channel: InsightChannel; reach: number; views: number; engagements: number; clicks: number; spend: number };
export type TopPost = {
  postId: string;
  headline: string;
  format: PostFormat;
  thumbnailUrl: string | null;
  reach: number;
  views: number;
  engagements: number;
  clicks: number;
  channels: InsightChannel[];
};

export type Analytics = {
  days: number;
  totals: MetricTotals;
  previousTotals: MetricTotals;
  postsPublished: number;
  daily: DailyMetrics[];
  channels: ChannelMetrics[];
  topPosts: TopPost[];
  status: InsightsStatus;
};

export type PostChannelInsights = {
  publicationId: string;
  channel: InsightChannel;
  pageName: string;
  asOf: string;
  reach: number | null;
  views: number | null;
  videoPlays: number | null;
  engagements: number | null;
  clicks: number | null;
  spend: number | null;
};

export type PublicationReach = { publicationId: string; reach: number; engagements: number };

export function useAnalytics(days: number) {
  return useQuery({
    queryKey: ['analytics', days],
    queryFn: () => api<Analytics>(`/analytics?days=${days}`),
    placeholderData: (previous) => previous, // keep the frame while another range loads
  });
}

export function usePostInsights(postId: string, enabled = true) {
  return useQuery({ queryKey: ['analytics', 'post', postId], queryFn: () => api<PostChannelInsights[]>(`/analytics/posts/${postId}`), enabled });
}

// One Map per response, shared by every calendar chip (instead of a linear find per chip per render).
const reachMaps = new WeakMap<PublicationReach[], Map<string, PublicationReach>>();
const toReachMap = (rows: PublicationReach[]) => {
  let map = reachMaps.get(rows);
  if (!map) {
    map = new Map(rows.map((r) => [r.publicationId, r]));
    reachMaps.set(rows, map);
  }
  return map;
};

/** Latest reach per publication, keyed by publication id. */
export function usePublicationReach() {
  return useQuery({
    queryKey: ['analytics', 'publications'],
    queryFn: () => api<PublicationReach[]>('/analytics/publications'),
    staleTime: 5 * 60_000,
    select: toReachMap,
  });
}

export function useRefreshInsights() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => api<InsightsStatus>('/analytics/refresh', { method: 'POST' }),
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: ['analytics'] });
      void queryClient.invalidateQueries({ queryKey: ['ads'] });
    },
  });
}

/** Full under 10,000, compact above (1,284 / 12.9K / 4.2M). */
export function formatCount(value: number) {
  return Math.abs(value) < 10_000
    ? new Intl.NumberFormat().format(value)
    : new Intl.NumberFormat(undefined, { notation: 'compact', maximumFractionDigits: 1 }).format(value);
}

/** Change versus the previous period as a fraction, or null when there's nothing to compare. */
export function change(current: number, previous: number) {
  return previous > 0 ? (current - previous) / previous : null;
}

/**
 * Channel colors (validated categorical slots: blue, magenta, yellow — light and dark steps).
 * Marks only; text next to them stays in text colors.
 */
export const CHANNEL_STYLE: Record<InsightChannel, { label: string; fill: string; bg: string }> = {
  Facebook: { label: 'Facebook', fill: 'fill-[#2a78d6] dark:fill-[#3987e5]', bg: 'bg-[#2a78d6] dark:bg-[#3987e5]' },
  Instagram: { label: 'Instagram', fill: 'fill-[#e87ba4] dark:fill-[#d55181]', bg: 'bg-[#e87ba4] dark:bg-[#d55181]' },
  Ad: { label: 'Paid ads', fill: 'fill-[#eda100] dark:fill-[#c98500]', bg: 'bg-[#eda100] dark:bg-[#c98500]' },
};
