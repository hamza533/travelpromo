'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, uploadWithProgress } from '@/lib/api-client';
import type { MusicMood, MusicTrack } from './types';

export const musicKeys = { all: ['music'] as const };

export function useMusic({ enabled = true }: { enabled?: boolean } = {}) {
  return useQuery({ queryKey: musicKeys.all, queryFn: () => api<MusicTrack[]>('/music'), enabled });
}

function useInvalidateMusic() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: musicKeys.all }),
      queryClient.invalidateQueries({ queryKey: ['settings'] }), // storage meter
    ]);
}

export function useUploadMusic() {
  const invalidate = useInvalidateMusic();
  return useMutation({
    mutationFn: ({ file, mood, onProgress }: { file: File; mood?: MusicMood; onProgress: (f: number) => void }) => {
      const form = new FormData();
      form.append('file', file);
      if (mood) form.append('mood', mood);
      return uploadWithProgress<MusicTrack>('/music', form, onProgress);
    },
    onSuccess: invalidate,
  });
}

export function useUpdateMusic() {
  const invalidate = useInvalidateMusic();
  return useMutation({
    mutationFn: ({ id, title, mood }: { id: string; title: string; mood: MusicMood }) => api<MusicTrack>(`/music/${id}`, { method: 'PUT', body: { title, mood } }),
    onSuccess: invalidate,
  });
}

export function useDeleteMusic() {
  const invalidate = useInvalidateMusic();
  return useMutation({ mutationFn: (id: string) => api<void>(`/music/${id}`, { method: 'DELETE' }), onSuccess: invalidate });
}
