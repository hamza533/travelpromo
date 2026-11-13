'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, uploadWithProgress } from '@/lib/api-client';
import type { PostFormat } from '@/features/library/types';
import type { SamplePost, SampleScope } from './types';

export const sampleKeys = {
  all: ['samples'] as const,
  agency: () => [...sampleKeys.all, 'agency'] as const,
  campaign: (campaignId: string) => [...sampleKeys.all, 'campaign', campaignId] as const,
  byIds: (ids: string[]) => [...sampleKeys.all, 'ids', ids.join(',')] as const,
};

/** Follow samples while the AI is still reading them. */
const pollWhileReading = (samples: SamplePost[] | undefined) => (samples?.some((s) => s.status === 'Analyzing') ? 3000 : false);

export function useAgencySamples() {
  return useQuery({ queryKey: sampleKeys.agency(), queryFn: () => api<SamplePost[]>('/samples'), refetchInterval: (q) => pollWhileReading(q.state.data) });
}

export function useCampaignSamples(campaignId: string, enabled = true) {
  return useQuery({
    queryKey: sampleKeys.campaign(campaignId),
    queryFn: () => api<SamplePost[]>(`/samples?campaignId=${campaignId}`),
    enabled,
  });
}

/** Specific samples (the ones uploaded in the campaign builder). */
export function useSamplesByIds(ids: string[]) {
  return useQuery({
    queryKey: sampleKeys.byIds(ids),
    queryFn: () => api<SamplePost[]>(`/samples?ids=${ids.join(',')}`),
    enabled: ids.length > 0,
    refetchInterval: (q) => pollWhileReading(q.state.data),
  });
}

function useInvalidateSamples() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: sampleKeys.all }),
      queryClient.invalidateQueries({ queryKey: ['settings'] }), // storage meter
    ]);
}

export function useUploadSample() {
  const invalidate = useInvalidateSamples();
  return useMutation({
    mutationFn: ({ format, scope, files, exampleCaption, onProgress }: { format: PostFormat; scope: SampleScope; files: File[]; exampleCaption?: string; onProgress: (f: number) => void }) => {
      const form = new FormData();
      form.append('format', format);
      form.append('scope', scope);
      for (const file of files) form.append('files', file);
      if (exampleCaption?.trim()) form.append('exampleCaption', exampleCaption.trim());
      return uploadWithProgress<SamplePost>('/samples', form, onProgress);
    },
    onSuccess: invalidate,
  });
}

export function useUpdateSampleCaption() {
  const invalidate = useInvalidateSamples();
  return useMutation({
    mutationFn: ({ id, exampleCaption }: { id: string; exampleCaption: string | null }) => api<SamplePost>(`/samples/${id}`, { method: 'PUT', body: { exampleCaption } }),
    onSuccess: invalidate,
  });
}

export function useRetrySample() {
  const invalidate = useInvalidateSamples();
  return useMutation({ mutationFn: (id: string) => api<SamplePost>(`/samples/${id}/retry`, { method: 'POST' }), onSuccess: invalidate });
}

export function useDeleteSample() {
  const invalidate = useInvalidateSamples();
  return useMutation({ mutationFn: (id: string) => api<void>(`/samples/${id}`, { method: 'DELETE' }), onSuccess: invalidate });
}
