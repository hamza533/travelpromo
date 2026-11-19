'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';

/** Settings → WhatsApp. Owner changes it; everyone reads it (to know which buttons to show). */
export type WhatsAppSettings = {
  linksEnabled: boolean;
  linkMessageTemplate: string;
  defaultLinkMessageTemplate: string;
  statusShareEnabled: boolean;
  /** The number from Agency profile, as typed. */
  number: string | null;
  countryCode: string | null;
  /** The number in the form WhatsApp needs ("923001234567"); null = missing or can't be converted. */
  internationalNumber: string | null;
  previewMessage: string | null;
  previewUrl: string | null;
  /** "WhatsApp chats" as an ad goal (the ad's button opens a chat). */
  clickToChatAdsEnabled: boolean;
  /** Greeting customers see when a chat ad opens WhatsApp; null = the default. */
  adGreeting: string | null;
  defaultAdGreeting: string;
};

export type UpdateWhatsAppSettings = Pick<WhatsAppSettings, 'linksEnabled' | 'linkMessageTemplate' | 'statusShareEnabled' | 'clickToChatAdsEnabled'> & {
  /** Empty = use the default greeting. */
  adGreeting: string;
};

/** A tap-to-chat link for a post or tour, or the reason there isn't one. */
export type WhatsAppLink = { available: boolean; url: string | null; message: string | null; reason: string | null };

const settingsKey = ['settings', 'whatsapp'] as const;

export function useWhatsAppSettings() {
  return useQuery({ queryKey: settingsKey, queryFn: () => api<WhatsAppSettings>('/settings/whatsapp') });
}

export function useUpdateWhatsAppSettings() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: UpdateWhatsAppSettings) => api<WhatsAppSettings>('/settings/whatsapp', { method: 'PUT', body }),
    onSuccess: (data) => {
      queryClient.setQueryData(settingsKey, data);
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-link'] });
    },
  });
}

/** Fetched on demand (when the button is pressed), so lists don't fire one request per card. */
export function fetchWhatsAppLink(kind: 'posts' | 'tours', id: string) {
  return api<WhatsAppLink>(`/${kind}/${id}/whatsapp-link`);
}

// ── AI assistant ─────────────────────────────────────────────────────────────

export type AssistantMode = 'Off' | 'Suggest' | 'Auto';

export type WhatsAppAssistant = {
  mode: AssistantMode;
  voiceNotesEnabled: boolean;
  knowledgeText: string | null;
  handoverMessage: string | null;
  afterHoursMessage: string | null;
  defaultHandoverMessage: string;
  defaultAfterHoursMessage: string;
  maxAiRepliesBeforeHandover: number;
  notifyByEmailOnHandover: boolean;
  /** Bit mask, bit 0 = Sunday … bit 6 = Saturday. */
  openDays: number;
  /** "HH:mm" in the agency's time zone; null = all day. */
  opensAt: string | null;
  closesAt: string | null;
  timeZone: string;
  connected: boolean;
  modelAvailable: boolean;
  usesOwnModel: boolean;
};

export type UpdateWhatsAppAssistant = Omit<WhatsAppAssistant, 'defaultHandoverMessage' | 'defaultAfterHoursMessage' | 'timeZone' | 'connected' | 'modelAvailable' | 'usesOwnModel'>;

const assistantKey = ['settings', 'whatsapp', 'assistant'] as const;

export function useWhatsAppAssistant() {
  return useQuery({ queryKey: assistantKey, queryFn: () => api<WhatsAppAssistant>('/settings/whatsapp/assistant') });
}

export function useUpdateWhatsAppAssistant() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: UpdateWhatsAppAssistant) => api<WhatsAppAssistant>('/settings/whatsapp/assistant', { method: 'PUT', body }),
    onSuccess: (data) => queryClient.setQueryData(assistantKey, data),
  });
}

// ── Follow-ups (approved templates) ──────────────────────────────────────────

export type TemplatePurpose = 'StillInterested' | 'EnquiryUpdate';
export type TemplateStatus = 'Draft' | 'Pending' | 'Approved' | 'Rejected' | 'Paused' | 'Disabled';

export type FollowUpTemplate = {
  id: string;
  purpose: TemplatePurpose;
  category: 'Marketing' | 'Utility';
  body: string;
  status: TemplateStatus;
  rejectionReason: string | null;
};

export type FollowUps = {
  enabled: boolean;
  connected: boolean;
  templates: FollowUpTemplate[];
  /** Estimated Meta price per message (USD) for the agency's country; null = not known here. */
  rates: { countryCode: string | null; marketing: number | null; utility: number | null; rateCardUrl: string };
  thisMonth: { replies: number; freeReplies: number; followUps: number };
};

const followUpsKey = ['settings', 'whatsapp', 'follow-ups'] as const;

export function useFollowUps(enabled = true) {
  return useQuery({ queryKey: followUpsKey, queryFn: () => api<FollowUps>('/settings/whatsapp/follow-ups'), enabled });
}

export function useUpdateFollowUps() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: { enabled: boolean; stillInterestedText?: string | null; enquiryUpdateText?: string | null }) =>
      api<FollowUps>('/settings/whatsapp/follow-ups', { method: 'PUT', body }),
    onSuccess: (data) => queryClient.setQueryData(followUpsKey, data),
  });
}
