'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { authApi } from '@/lib/api-client';
import type { LoginValues, RegisterValues } from './schemas';

export type SessionUser = {
  userId: string;
  agencyId: string;
  email: string;
  fullName: string;
  expiresAt: string;
};

export const sessionKey = ['session'] as const;

export function useSession() {
  return useQuery({ queryKey: sessionKey, queryFn: () => authApi<SessionUser>('/session'), staleTime: Infinity });
}

export function useLogin() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (values: LoginValues) => authApi<SessionUser>('/login', { method: 'POST', body: values }),
    onSuccess: (user) => {
      queryClient.clear();
      queryClient.setQueryData(sessionKey, user);
    },
  });
}

export function useRegister() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (values: RegisterValues) => authApi<SessionUser>('/register', { method: 'POST', body: values }),
    onSuccess: (user) => {
      queryClient.clear();
      queryClient.setQueryData(sessionKey, user);
    },
  });
}

export function useLogout() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => authApi<void>('/logout', { method: 'POST' }),
    onSuccess: () => queryClient.clear(),
  });
}
