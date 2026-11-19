'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import type { Post, PostFormat, PostStatus, Publication, PublicationStatus } from './types';

export const postKeys = {
  all: ['posts'] as const,
  list: (filters: { status?: PostStatus; format?: PostFormat; folder?: string | null }) => [...postKeys.all, 'list', filters] as const,
  detail: (id: string) => [...postKeys.all, 'detail', id] as const,
};
const publicationsKey = ['publications'] as const;

/** Poll while something is about to go out or waiting for Meta's answer. */
function pollWhilePublishing(publications: Publication[]): number | false {
  // Checked first: during prerender there's no data, and reading the clock there is an error
  // under Cache Components (it would freeze into the static shell).
  if (publications.length === 0) return false;
  const soon = Date.now() + 2 * 60_000;
  return publications.some((p) => p.status === 'Publishing' || (p.status === 'Scheduled' && Date.parse(p.scheduledForUtc) <= soon))
    ? 4000
    : false;
}

export function usePosts(filters: { status?: PostStatus; format?: PostFormat; folder?: string | null } = {}) {
  const params = new URLSearchParams();
  if (filters.status) params.set('status', filters.status);
  if (filters.format) params.set('format', filters.format);
  if (filters.folder) params.set('folder', filters.folder);
  const query = params.size ? `?${params}` : '';

  return useQuery({
    queryKey: postKeys.list(filters),
    queryFn: () => api<Post[]>(`/posts${query}`),
    refetchInterval: (q) => pollWhilePublishing((q.state.data ?? []).flatMap((p) => p.publications)),
  });
}

export function usePost(id: string) {
  return useQuery({
    queryKey: postKeys.detail(id),
    queryFn: () => api<Post>(`/posts/${id}`),
    refetchInterval: (q) => pollWhilePublishing(q.state.data?.publications ?? []),
  });
}

export function usePublications(status?: PublicationStatus) {
  return useQuery({
    queryKey: [...publicationsKey, status ?? 'all'],
    queryFn: () => api<Publication[]>(`/publications${status ? `?status=${status}` : ''}`),
    refetchInterval: (q) => pollWhilePublishing(q.state.data ?? []),
  });
}

/** Everything that shows posts/publications (library, review screen, storage meter) refreshes. */
function useInvalidateContent() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: postKeys.all }),
      queryClient.invalidateQueries({ queryKey: publicationsKey }),
      queryClient.invalidateQueries({ queryKey: ['campaigns'] }),
      queryClient.invalidateQueries({ queryKey: ['settings'] }),
    ]);
}

export function useUpdatePost(id: string) {
  const invalidate = useInvalidateContent();
  return useMutation({
    mutationFn: (body: { caption: string; hashtags: string[] }) => api<Post>(`/posts/${id}`, { method: 'PUT', body }),
    onSuccess: invalidate,
  });
}

export function useSavePosts() {
  const invalidate = useInvalidateContent();
  return useMutation({
    mutationFn: (postIds: string[]) => api<{ saved: number }>('/posts/save', { method: 'POST', body: { postIds } }),
    onSuccess: invalidate,
  });
}

export function useDeletePost() {
  const invalidate = useInvalidateContent();
  return useMutation({
    mutationFn: (id: string) => api<void>(`/posts/${id}`, { method: 'DELETE' }),
    onSuccess: invalidate,
  });
}

export type PublishRequest = {
  metaAccountId: string;
  publishToFacebook: boolean;
  publishToInstagram: boolean;
  captionOverride: string | null;
  createAd: boolean;
  dailyBudget: number | null;
  /** Paid ads: 'Reach' (default) or 'WhatsAppChats', and the markets (default: the agency's country). */
  adGoal?: 'Reach' | 'WhatsAppChats';
  adCountries?: string[];
  /** Add the WhatsApp chat link to the caption (omitted = follow Settings → WhatsApp). */
  includeWhatsAppLink?: boolean;
  /** "YYYY-MM-DDTHH:mm" in the agency's time zone; null = now. */
  scheduledForLocal: string | null;
};

export function usePublishPost(postId: string) {
  const invalidate = useInvalidateContent();
  return useMutation({
    mutationFn: (body: PublishRequest) => api<Publication>(`/posts/${postId}/publications`, { method: 'POST', body }),
    onSuccess: invalidate,
  });
}

/** Moves a scheduled publication; `scheduledForLocal` is "YYYY-MM-DDTHH:mm" in the agency's time zone. */
export function useReschedulePublication() {
  const invalidate = useInvalidateContent();
  return useMutation({
    mutationFn: ({ id, scheduledForLocal }: { id: string; scheduledForLocal: string }) =>
      api<Publication>(`/publications/${id}`, { method: 'PATCH', body: { scheduledForLocal } }),
    onSettled: invalidate,
  });
}

export function usePublicationAction(action: 'cancel' | 'retry') {
  const invalidate = useInvalidateContent();
  return useMutation({
    mutationFn: (id: string) => api<Publication>(`/publications/${id}/${action}`, { method: 'POST' }),
    onSuccess: invalidate,
  });
}
