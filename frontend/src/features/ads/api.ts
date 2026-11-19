'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import type { PostFormat } from '@/features/library/types';

export type AdChangeAction = 'Activated' | 'Paused' | 'BudgetChanged' | 'EndDateChanged';

export type AdChange = { action: AdChangeAction; detail: string; by: string; at: string };

export type Ad = {
  id: string;
  postId: string;
  postHeadline: string;
  format: PostFormat;
  thumbnailUrl: string | null;
  pageName: string;
  metaAdId: string;
  /** Meta's effective status: ACTIVE, PAUSED, CAMPAIGN_PAUSED, PENDING_REVIEW, DISAPPROVED… */
  status: string;
  isActive: boolean;
  isManageable: boolean;
  dailyBudget: number;
  currency: string | null;
  endTime: string | null;
  createdAt: string;
  lastSyncedAt: string | null;
  lastError: string | null;
  reach: number | null;
  views: number | null;
  clicks: number | null;
  spend: number | null;
  history: AdChange[];
  /** What the ad is optimised for. */
  goal: 'Reach' | 'WhatsAppChats';
};

const adsKey = ['ads'] as const;

export function useAds() {
  return useQuery({ queryKey: adsKey, queryFn: () => api<Ad[]>('/ads') });
}

function useAdMutation<TVars>(fn: (vars: TVars) => Promise<Ad>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: (ad) => {
      queryClient.setQueryData<Ad[]>(adsKey, (list) => list?.map((a) => (a.id === ad.id ? ad : a)));
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: adsKey }),
  });
}

export function useRefreshAd() {
  return useAdMutation((id: string) => api<Ad>(`/ads/${id}/refresh`, { method: 'POST' }));
}

export function useSetAdStatus() {
  return useAdMutation(({ id, activate }: { id: string; activate: boolean }) => api<Ad>(`/ads/${id}/status`, { method: 'POST', body: { activate } }));
}

export function useUpdateAd() {
  return useAdMutation(({ id, ...body }: { id: string; dailyBudget?: number; endDate?: string; clearEndDate: boolean }) =>
    api<Ad>(`/ads/${id}`, { method: 'PATCH', body }),
  );
}

export function formatMoney(value: number | null | undefined, currency: string | null) {
  if (value === null || value === undefined) return '—';
  try {
    return new Intl.NumberFormat(undefined, currency ? { style: 'currency', currency, maximumFractionDigits: 2 } : { maximumFractionDigits: 2 }).format(value);
  } catch {
    return `${value.toFixed(2)} ${currency ?? ''}`.trim();
  }
}

export const compact = new Intl.NumberFormat(undefined, { notation: 'compact', maximumFractionDigits: 1 });
