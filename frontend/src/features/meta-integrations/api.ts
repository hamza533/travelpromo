'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';

export type MetaAccount = {
  id: string;
  facebookPageId: string;
  pageName: string;
  instagramBusinessAccountId: string | null;
  adAccountId: string | null;
  tokenExpiresAt: string | null;
  connectedAt: string;
  viaFacebookLogin: boolean;
  revokedAt: string | null;
  revokedReason: string | null;
};

export type ConnectMetaAccountRequest = {
  facebookPageId: string;
  pageName: string;
  instagramBusinessAccountId: string | null;
  adAccountId: string | null;
  accessToken: string;
  tokenExpiresAt: string | null;
};

export type MetaLoginStatus = { available: boolean; redirectUri: string };
export type MetaPageOption = { id: string; name: string; instagramBusinessAccountId: string | null; instagramUsername: string | null };
export type MetaAdAccountOption = { id: string; name: string; currency: string | null };
export type MetaConnectSession = {
  id: string;
  facebookUserName: string;
  tokenExpiresAt: string | null;
  expiresAt: string;
  pages: MetaPageOption[];
  adAccounts: MetaAdAccountOption[];
  alreadyConnectedPageIds: string[];
};

const metaAccountsKey = ['meta-accounts'] as const;

export function useMetaAccounts() {
  return useQuery({ queryKey: metaAccountsKey, queryFn: () => api<MetaAccount[]>('/meta-accounts') });
}

export function useConnectMetaAccount() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: ConnectMetaAccountRequest) => api<MetaAccount>('/meta-accounts', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: metaAccountsKey }),
  });
}

export function useDisconnectMetaAccount() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => api<void>(`/meta-accounts/${id}`, { method: 'DELETE' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: metaAccountsKey }),
  });
}

export function useMetaLoginStatus() {
  return useQuery({ queryKey: [...metaAccountsKey, 'login-status'], queryFn: () => api<MetaLoginStatus>('/meta-accounts/login/status'), staleTime: 60_000 });
}

/** Gets Facebook's consent URL and leaves the app to go there. */
export function useStartMetaLogin() {
  return useMutation({
    mutationFn: () => api<{ url: string }>('/meta-accounts/login/start', { method: 'POST' }),
    // A full navigation: Facebook's dialog can't be framed or fetched.
    onSuccess: ({ url }) => window.location.assign(url),
  });
}

export function useMetaConnectSession(id: string | null) {
  return useQuery({
    queryKey: [...metaAccountsKey, 'session', id],
    queryFn: () => api<MetaConnectSession>(`/meta-accounts/login/sessions/${id}`),
    enabled: id !== null,
    retry: false,
  });
}

export function useFinishMetaConnect(sessionId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: { pageIds: string[]; adAccountId: string | null }) =>
      api<MetaAccount[]>(`/meta-accounts/login/sessions/${sessionId}/connect`, { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: metaAccountsKey }),
  });
}

/** Revoked (disconnected, removed on Facebook, dead token) or past its expiry date. */
export const isExpired = (account: MetaAccount) =>
  account.revokedAt !== null || (account.tokenExpiresAt !== null && new Date(account.tokenExpiresAt).getTime() <= Date.now());
