'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, uploadWithProgress } from '@/lib/api-client';
import type { BrandKit } from '@/features/brand-kit/api';

export type ToneOfVoice = 'Friendly' | 'Luxury' | 'Adventurous' | 'Professional';

export type AgencyProfile = {
  name: string;
  tagline: string | null;
  contactPhone: string | null;
  whatsAppNumber: string | null;
  website: string | null;
  email: string | null;
  city: string | null;
  /** ISO country code ("PK"): turns local numbers into international ones for WhatsApp links. */
  countryCode: string | null;
};

export type Preferences = {
  captionLanguage: string;
  toneOfVoice: ToneOfVoice;
  defaultCurrency: string;
  timeZone: string;
  defaultHashtags: string[];
  defaultCallToAction: string;
  useEmojis: boolean;
  allowGenerativeVideo: boolean;
  /** Most AI clips per calendar month (UTC). */
  monthlyAiClipLimit: number;
};

/** Paid AI footage this month: allowance, use and the estimate for the next generation. */
export type AiVideoUsage = {
  allowed: boolean;
  monthlyLimit: number;
  clipsUsed: number;
  clipsGenerated: number;
  secondsGenerated: number;
  remaining: number;
  /** What the next generation would reserve (0 when the allowance can't cover one clip per concept). */
  clipsPerRound: number;
  /** Most clips one generation can use (when the allowance isn't the limit). */
  maxClipsPerRound: number;
  clipSeconds: number;
  pricePerSecondUsd: number;
  estimatedCostPerRoundUsd: number;
  estimatedSpendThisMonthUsd: number;
};

const aiVideoKey = ['settings', 'ai-video'] as const;

export function useAiVideoUsage(enabled = true) {
  return useQuery({ queryKey: aiVideoKey, queryFn: () => api<AiVideoUsage>('/settings/ai-video'), enabled });
}

export const usd = new Intl.NumberFormat(undefined, { style: 'currency', currency: 'USD', maximumFractionDigits: 2 });

export type StorageUsage = { usedBytes: number; quotaBytes: number };

export type AgencySettings = { profile: AgencyProfile; preferences: Preferences; storage: StorageUsage };

export type TeamRole = 'Owner' | 'Editor' | 'Reviewer';
export type Account = { userId: string; email: string; fullName: string; agencyName: string; role: TeamRole };

const settingsKey = ['settings'] as const;
const accountKey = ['account'] as const;
const brandKitKey = ['brand-kit'] as const;

export function useSettings() {
  return useQuery({ queryKey: settingsKey, queryFn: () => api<AgencySettings>('/settings') });
}

export function useUpdateProfile() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: AgencyProfile) => api<AgencyProfile>('/settings/profile', { method: 'PUT', body }),
    onSuccess: (profile) => {
      queryClient.setQueryData<AgencySettings>(settingsKey, (old) => (old ? { ...old, profile } : old));
      // The WhatsApp tab shows the number in the form chat links use.
      void queryClient.invalidateQueries({ queryKey: ['settings', 'whatsapp'] });
      // The agency name and contact details also appear in the brand-kit preview.
      void queryClient.invalidateQueries({ queryKey: brandKitKey });
      void queryClient.invalidateQueries({ queryKey: accountKey });
    },
  });
}

export function useUpdatePreferences() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: Preferences) => api<Preferences>('/settings/preferences', { method: 'PUT', body }),
    onSuccess: (preferences) => {
      queryClient.setQueryData<AgencySettings>(settingsKey, (old) => (old ? { ...old, preferences } : old));
      void queryClient.invalidateQueries({ queryKey: aiVideoKey });
    },
  });
}

/** Logo changes alter storage usage too, so both caches refresh. */
function useLogoMutation<TVariables>(mutationFn: (variables: TVariables) => Promise<BrandKit>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSuccess: (kit) => {
      queryClient.setQueryData(brandKitKey, kit);
      void queryClient.invalidateQueries({ queryKey: settingsKey });
    },
  });
}

export function useUploadLogo() {
  return useLogoMutation((file: File) => {
    const form = new FormData();
    form.append('file', file);
    // Same route as other uploads: straight to the API when hosted (see uploadWithProgress).
    return uploadWithProgress<BrandKit>('/settings/logo', form, () => {});
  });
}

export function useRemoveLogo() {
  return useLogoMutation(() => api<BrandKit>('/settings/logo', { method: 'DELETE' }));
}

export function useAccount() {
  return useQuery({ queryKey: accountKey, queryFn: () => api<Account>('/account') });
}

export function useUpdateAccount() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: { fullName: string }) => api<Account>('/account', { method: 'PUT', body }),
    onSuccess: (account) => queryClient.setQueryData(accountKey, account),
  });
}

export function useChangePassword() {
  return useMutation({
    mutationFn: (body: { currentPassword: string; newPassword: string }) =>
      api<void>('/account/password', { method: 'POST', body }),
  });
}
