'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';

export type BrandKit = {
  agencyName: string;
  logoUrl: string | null;
  primaryColor: string;
  secondaryColor: string;
  accentColor: string;
  fontFamily: string;
  updatedAt: string;
};

/** The logo is managed separately (Settings → upload), so it isn't part of this request. */
export type UpsertBrandKitRequest = Pick<BrandKit, 'primaryColor' | 'secondaryColor' | 'accentColor' | 'fontFamily'>;

const brandKitKey = ['brand-kit'] as const;

export function useBrandKit() {
  return useQuery({ queryKey: brandKitKey, queryFn: () => api<BrandKit>('/brand-kit') });
}

export function useSaveBrandKit() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: UpsertBrandKitRequest) => api<BrandKit>('/brand-kit', { method: 'PUT', body }),
    onSuccess: (kit) => queryClient.setQueryData(brandKitKey, kit),
  });
}
