'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';

export type ConversationStatus = 'Open' | 'NeedsReply' | 'Closed';
export type LeadStatus = 'New' | 'Qualified' | 'Booked' | 'Lost';
export type ConversationSource = 'Direct' | 'Link' | 'Ad';
export type MessageAuthor = 'Customer' | 'Assistant' | 'Staff' | 'PhoneApp' | 'System';
export type MessageStatus = 'Received' | 'Suggested' | 'Pending' | 'Sent' | 'Delivered' | 'Read' | 'Failed' | 'Discarded';
export type InboxFilter = 'All' | 'NeedsReply' | 'Mine' | 'Unread' | 'Closed';

export type ConversationSummary = {
  id: string;
  displayName: string;
  phone: string | null;
  lastMessagePreview: string | null;
  lastMessageAt: string;
  unreadCount: number;
  status: ConversationStatus;
  leadStatus: LeadStatus;
  source: ConversationSource;
  tourTitle: string | null;
  aiPaused: boolean;
  /** Free replies are allowed (within 24 hours of the customer's last message). */
  windowOpen: boolean;
  windowClosesAt: string | null;
  assignedUserId: string | null;
  assignedName: string | null;
  optedOut: boolean;
  hasSuggestion: boolean;
};

export type Lead = {
  name: string | null;
  travelDates: string | null;
  groupSize: number | null;
  budget: string | null;
  pickupCity: string | null;
  notes: string | null;
};

export type InboxMessage = {
  id: string;
  direction: 'Inbound' | 'Outbound';
  author: MessageAuthor;
  authorName: string | null;
  type: string;
  text: string | null;
  transcript: string | null;
  /** Path under the app's API (signed-in only), e.g. "/whatsapp/media/{id}". */
  mediaUrl: string | null;
  status: MessageStatus;
  error: string | null;
  sentAt: string;
};

export type ConversationDetail = {
  conversation: ConversationSummary;
  lead: Lead;
  summary: string | null;
  aiPausedReason: string | null;
  handoverReason: string | null;
  sourceTourId: string | null;
  sourcePostId: string | null;
  followUpOptIn: boolean;
  messages: InboxMessage[];
};

export type InboxSummary = { connected: boolean; unread: number; needsReply: number };

export type WhatsAppConnection = {
  connected: boolean;
  displayPhoneNumber: string | null;
  verifiedName: string | null;
  mode: 'EmbeddedSignup' | 'Coexistence' | 'DevConfig' | null;
  connectedAt: string | null;
  lastError: string | null;
  signupAvailable: boolean;
  appId: string | null;
  signupConfigId: string | null;
  testNumberAvailable: boolean;
  canSyncPhoneApp: boolean;
};

export type SignupResult = { code: string; wabaId: string; phoneNumberId: string; businessId: string | null; phoneApp: boolean };

const summaryKey = ['whatsapp', 'summary'] as const;
const connectionKey = ['whatsapp', 'connection'] as const;
const listKey = (filter: InboxFilter, search: string) => ['whatsapp', 'conversations', filter, search] as const;
const detailKey = (id: string) => ['whatsapp', 'conversation', id] as const;

/** Drives the Inbox item in the sidebar (shown once a number is connected) and its unread badge. */
export function useInboxSummary() {
  return useQuery({ queryKey: summaryKey, queryFn: () => api<InboxSummary>('/whatsapp/summary'), refetchInterval: 20_000, staleTime: 10_000 });
}

export function useConversations(filter: InboxFilter, search: string) {
  return useQuery({
    queryKey: listKey(filter, search),
    queryFn: () => api<ConversationSummary[]>(`/whatsapp/conversations?filter=${filter}${search ? `&search=${encodeURIComponent(search)}` : ''}`),
    refetchInterval: 5_000,
  });
}

export function useConversation(id: string | null) {
  return useQuery({
    queryKey: detailKey(id ?? ''),
    queryFn: () => api<ConversationDetail>(`/whatsapp/conversations/${id}`),
    enabled: !!id,
    refetchInterval: 3_000,
  });
}

/** Every change returns the updated conversation; refresh the lists around it. */
function useConversationMutation<TBody>(fn: (body: TBody) => Promise<ConversationDetail>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: (detail) => {
      queryClient.setQueryData(detailKey(detail.conversation.id), detail);
      void queryClient.invalidateQueries({ queryKey: ['whatsapp', 'conversations'] });
      void queryClient.invalidateQueries({ queryKey: summaryKey });
    },
  });
}

export const useSendReply = (id: string) =>
  useConversationMutation((text: string) => api<ConversationDetail>(`/whatsapp/conversations/${id}/messages`, { method: 'POST', body: { text } }));

export const useSendSuggestion = (id: string) =>
  useConversationMutation(({ messageId, text }: { messageId: string; text: string | null }) =>
    api<ConversationDetail>(`/whatsapp/conversations/${id}/suggestions/${messageId}/send`, { method: 'POST', body: { text } }));

export const useDiscardSuggestion = (id: string) =>
  useConversationMutation((messageId: string) => api<ConversationDetail>(`/whatsapp/conversations/${id}/suggestions/${messageId}`, { method: 'DELETE' }));

export const useSetAiPaused = (id: string) =>
  useConversationMutation((paused: boolean) => api<ConversationDetail>(`/whatsapp/conversations/${id}/ai`, { method: 'POST', body: { paused } }));

export type ConversationUpdate = {
  status?: ConversationStatus;
  leadStatus?: LeadStatus;
  lead?: Lead;
  assignedUserId?: string;
  unassign?: boolean;
  followUpOptIn?: boolean;
};

export const useUpdateConversation = (id: string) =>
  useConversationMutation((body: ConversationUpdate) => api<ConversationDetail>(`/whatsapp/conversations/${id}`, { method: 'PATCH', body }));

export function useMarkRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => api<void>(`/whatsapp/conversations/${id}/read`, { method: 'POST' }),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: summaryKey }),
  });
}

// ── Connection (Settings → WhatsApp) ─────────────────────────────────────────

export function useWhatsAppConnection() {
  return useQuery({ queryKey: connectionKey, queryFn: () => api<WhatsAppConnection>('/whatsapp/connection') });
}

function useConnectionMutation<TBody>(fn: (body: TBody) => Promise<WhatsAppConnection>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: (data) => {
      queryClient.setQueryData(connectionKey, data);
      void queryClient.invalidateQueries({ queryKey: summaryKey });
    },
  });
}

export const useCompleteSignup = () =>
  useConnectionMutation((body: SignupResult) => api<WhatsAppConnection>('/whatsapp/connection/signup', { method: 'POST', body }));
export const useConnectTestNumber = () =>
  useConnectionMutation<void>(() => api<WhatsAppConnection>('/whatsapp/connection/test-number', { method: 'POST' }));
export const useSyncPhoneApp = () =>
  useConnectionMutation<void>(() => api<WhatsAppConnection>('/whatsapp/connection/sync-phone-app', { method: 'POST' }));
export const useDisconnectWhatsApp = () =>
  useConnectionMutation<void>(() => api<WhatsAppConnection>('/whatsapp/connection', { method: 'DELETE' }));

export const useSendFollowUp = (id: string) =>
  useConversationMutation((body: { purpose: 'StillInterested' | 'EnquiryUpdate'; updateText?: string }) =>
    api<ConversationDetail>(`/whatsapp/conversations/${id}/follow-ups`, { method: 'POST', body }));
