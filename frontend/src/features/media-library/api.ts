'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, uploadWithProgress } from '@/lib/api-client';
import type { MediaAsset, MediaAssetType, MediaTagCount } from './types';

export type MediaFilters = { type?: MediaAssetType; search?: string; tag?: string; readyOnly?: boolean; /** A folder id, 'unfiled', or null for everything. */ folder?: string | null };

export const mediaKeys = {
  all: ['media'] as const,
  list: (filters: MediaFilters) => [...mediaKeys.all, 'list', filters] as const,
  tags: () => [...mediaKeys.all, 'tags'] as const,
};

export function useMedia(filters: MediaFilters = {}, { enabled = true }: { enabled?: boolean } = {}) {
  const params = new URLSearchParams();
  if (filters.type) params.set('type', filters.type);
  if (filters.search) params.set('search', filters.search);
  if (filters.tag) params.set('tag', filters.tag);
  if (filters.readyOnly) params.set('status', 'Ready');
  if (filters.folder) params.set('folder', filters.folder);
  const query = params.size ? `?${params}` : '';

  return useQuery({
    queryKey: mediaKeys.list(filters),
    queryFn: () => api<MediaAsset[]>(`/media${query}`),
    enabled,
    // Uploads are processed in the background (renderer + AI tagging): follow them.
    refetchInterval: (q) => (q.state.data?.some((a) => a.status === 'Processing') ? 4000 : false),
  });
}

export function useMediaTags() {
  return useQuery({ queryKey: mediaKeys.tags(), queryFn: () => api<MediaTagCount[]>('/media/tags') });
}

function useInvalidateMedia() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: mediaKeys.all }),
      queryClient.invalidateQueries({ queryKey: ['settings'] }), // storage meter
    ]);
}

export function useUploadMedia() {
  const invalidate = useInvalidateMedia();
  return useMutation({
    mutationFn: ({ file, title, tags, onProgress, signal }: { file: File; title?: string; tags?: string[]; onProgress: (f: number) => void; signal?: AbortSignal }) => {
      const form = new FormData();
      form.append('file', file);
      if (title) form.append('title', title);
      if (tags?.length) form.append('tags', tags.join(','));
      return uploadWithProgress<MediaAsset>('/media', form, onProgress, signal);
    },
    onSuccess: invalidate,
  });
}

export function useUpdateMedia() {
  const invalidate = useInvalidateMedia();
  return useMutation({
    mutationFn: ({ id, title, tags }: { id: string; title: string; tags: string[] }) => api<MediaAsset>(`/media/${id}`, { method: 'PUT', body: { title, tags } }),
    onSuccess: invalidate,
  });
}

export function useDeleteMedia() {
  const invalidate = useInvalidateMedia();
  return useMutation({ mutationFn: (id: string) => api<void>(`/media/${id}`, { method: 'DELETE' }), onSuccess: invalidate });
}

export function useReprocessMedia() {
  const invalidate = useInvalidateMedia();
  return useMutation({ mutationFn: (id: string) => api<MediaAsset>(`/media/${id}/reprocess`, { method: 'POST' }), onSuccess: invalidate });
}
