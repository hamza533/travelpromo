'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import type { Campaign, CampaignStatus, CampaignStatusResponse, CampaignSummary, CreateCampaignRequest, TourDraft } from './types';

export const campaignKeys = {
  all: ['campaigns'] as const,
  list: () => [...campaignKeys.all, 'list'] as const,
  detail: (id: string) => [...campaignKeys.all, 'detail', id] as const,
};

/** States in which n8n is still working and the screen should keep polling. */
export const IN_PROGRESS: readonly CampaignStatus[] = ['Generating', 'Revising'];

export function useCampaigns() {
  return useQuery({
    queryKey: campaignKeys.list(),
    queryFn: () => api<CampaignSummary[]>('/campaigns'),
    // Keep list badges fresh while anything is rendering.
    refetchInterval: (query) => (query.state.data?.some((c) => IN_PROGRESS.includes(c.status)) ? 5000 : false),
  });
}

export function useCampaign(id: string) {
  return useQuery({
    queryKey: campaignKeys.detail(id),
    queryFn: () => api<Campaign>(`/campaigns/${id}`),
    refetchInterval: (query) => {
      const campaign = query.state.data;
      if (!campaign) return false;
      if (IN_PROGRESS.includes(campaign.status)) return 3000;
      // A post of this round is being published: follow Meta's result.
      if (campaign.posts.some((p) => p.publications.some((pub) => pub.status === 'Publishing' || pub.status === 'Scheduled'))) return 5000;
      return false;
    },
  });
}

export function useCreateCampaign() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: CreateCampaignRequest) => api<CampaignStatusResponse>('/campaigns', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: campaignKeys.list() }),
  });
}

/** AI fills the tour form from free-text notes (nothing is saved). */
export function useDraftTour() {
  return useMutation({ mutationFn: (prompt: string) => api<TourDraft>('/tours/draft', { method: 'POST', body: { prompt } }) });
}

/** Shared by the review actions: refresh the detail and list after any 202 command. */
export function useCampaignCommand<TBody>(id: string, action: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: TBody) => api<CampaignStatusResponse>(`/campaigns/${id}/${action}`, { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: campaignKeys.all }),
  });
}
