'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import type { Tour, TourRequest } from './types';

export const tourKeys = {
  all: ['tours'] as const,
  list: (search?: string, folder?: string | null) => [...tourKeys.all, 'list', search ?? '', folder ?? ''] as const,
};

/** `folder`: a folder id, 'unfiled', or null for all tours. */
export function useTours(search?: string, folder?: string | null) {
  const params = new URLSearchParams();
  if (search) params.set('search', search);
  if (folder) params.set('folder', folder);
  const query = params.size ? `?${params}` : '';
  return useQuery({ queryKey: tourKeys.list(search, folder), queryFn: () => api<Tour[]>(`/tours${query}`) });
}

export function useSaveTour() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, body }: { id?: string; body: TourRequest }) =>
      id ? api<Tour>(`/tours/${id}`, { method: 'PUT', body }) : api<Tour>('/tours', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: tourKeys.all }),
  });
}

export function useDeleteTour() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => api<void>(`/tours/${id}`, { method: 'DELETE' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: tourKeys.all }),
  });
}
