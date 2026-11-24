'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';

// Mirrors the API's AccessKeyDto / AccessKeysDto / AccessKeyActivityDto.

export type AccessKey = {
  id: string;
  name: string;
  /** "tp_" + 8 characters: enough to recognise a key, never enough to use it. */
  prefix: string;
  ownerName: string;
  isYours: boolean;
  canCreateDrafts: boolean;
  canSchedule: boolean;
  canPublish: boolean;
  createdAt: string;
  expiresAt: string | null;
  lastUsedAt: string | null;
  revokedAt: string | null;
  active: boolean;
};

export type AccessKeys = {
  keys: AccessKey[];
  /** What the signed-in member may give a new key (capped by their role). */
  canCreateDrafts: boolean;
  canSchedule: boolean;
  canPublish: boolean;
  /** The address connected tools use to reach TravelPromo. */
  apiUrl: string;
};

/** The new key and the only time its full value is shown. */
export type CreatedAccessKey = { key: AccessKey; secret: string };

export type AccessKeyActivity = { id: string; keyName: string; action: string; targetId: string | null; statusCode: number; at: string };

export type NewAccessKey = { name: string; createDrafts: boolean; schedule: boolean; publish: boolean; expiresInDays: number | null };

const keysKey = ['access-keys'] as const;
const activityKey = ['access-keys', 'activity'] as const;

export function useAccessKeys() {
  return useQuery({ queryKey: keysKey, queryFn: () => api<AccessKeys>('/access-keys') });
}

export function useAccessKeyActivity() {
  return useQuery({ queryKey: activityKey, queryFn: () => api<AccessKeyActivity[]>('/access-keys/activity') });
}

export function useCreateAccessKey() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: NewAccessKey) => api<CreatedAccessKey>('/access-keys', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keysKey }),
  });
}

export function useRevokeAccessKey() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => api<void>(`/access-keys/${id}`, { method: 'DELETE' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keysKey }),
  });
}
