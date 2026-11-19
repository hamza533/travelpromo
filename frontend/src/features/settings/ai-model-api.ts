'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';

export type AiProvider = 'OpenAI' | 'Anthropic' | 'Gemini' | 'Mistral' | 'DeepSeek' | 'XAi' | 'OpenRouter' | 'Groq' | 'Custom';

export type AiProviderInfo = {
  id: AiProvider;
  name: string;
  defaultBaseUrl: string | null;
  needsBaseUrl: boolean;
  understandsImages: boolean;
  suggestedModels: string[];
  keyHelpUrl: string | null;
};

export type AiModelSettings = {
  usingOwnModel: boolean;
  provider: AiProvider | null;
  model: string | null;
  baseUrl: string | null;
  keyHint: string | null;
  useForCopy: boolean;
  useForDrafts: boolean;
  useForTagging: boolean;
  useForChat: boolean;
  lastTestedAt: string | null;
  lastTestOk: boolean | null;
  lastTestMessage: string | null;
  providers: AiProviderInfo[];
};

export type SaveAiModelRequest = {
  provider: AiProvider;
  model: string;
  baseUrl: string | null;
  /** Null keeps the saved key. */
  apiKey: string | null;
  useForCopy: boolean;
  useForDrafts: boolean;
  useForTagging: boolean;
  useForChat: boolean;
};

export type AiModelProbe = { provider: AiProvider; model?: string | null; baseUrl: string | null; apiKey: string | null };
export type AiModelTestResult = { ok: boolean; message: string };

const key = ['settings', 'ai-model'] as const;

export function useAiModelSettings() {
  return useQuery({ queryKey: key, queryFn: () => api<AiModelSettings>('/settings/ai-model') });
}

function useSettingsMutation<T = void>(fn: (body: T) => Promise<AiModelSettings>) {
  const queryClient = useQueryClient();
  return useMutation({ mutationFn: fn, onSuccess: (data) => queryClient.setQueryData(key, data) });
}

export const useSaveAiModel = () => useSettingsMutation((body: SaveAiModelRequest) => api<AiModelSettings>('/settings/ai-model', { method: 'PUT', body }));

export const useRemoveAiModel = () => useSettingsMutation(() => api<AiModelSettings>('/settings/ai-model', { method: 'DELETE' }));

export function useTestAiModel() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: AiModelProbe) => api<AiModelTestResult>('/settings/ai-model/test', { method: 'POST', body }),
    onSettled: () => queryClient.invalidateQueries({ queryKey: key }),
  });
}

export function useListAiModels() {
  return useMutation({ mutationFn: (body: AiModelProbe) => api<string[]>('/settings/ai-model/models', { method: 'POST', body }) });
}
