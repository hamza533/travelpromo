'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import { useAccount, type TeamRole } from '@/features/settings/api';

export type { TeamRole };

export type TeamMember = { userId: string; email: string; fullName: string; role: TeamRole; isYou: boolean; joinedAt: string };
export type Invitation = { id: string; email: string; role: TeamRole; invitedBy: string; createdAt: string; expiresAt: string };
export type Team = { yourRole: TeamRole; members: TeamMember[]; invitations: Invitation[] };
export type CreatedInvitation = { invitation: Invitation; inviteUrl: string; emailSent: boolean };

export const ROLE_INFO: Record<TeamRole, { label: string; description: string }> = {
  Owner: { label: 'Owner', description: 'Everything, including the team' },
  Editor: { label: 'Editor', description: 'Creates, publishes and spends; no team settings' },
  Reviewer: { label: 'Reviewer', description: 'Reviews, edits captions, saves drafts; no publishing' },
};

const teamKey = ['team'] as const;

export function useTeam() {
  return useQuery({ queryKey: teamKey, queryFn: () => api<Team>('/team') });
}

function useInvalidateTeam() {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: teamKey });
}

export function useInvite() {
  const invalidate = useInvalidateTeam();
  return useMutation({
    mutationFn: (body: { email: string; role: TeamRole }) => api<CreatedInvitation>('/team/invitations', { method: 'POST', body }),
    onSuccess: invalidate,
  });
}

export function useRevokeInvitation() {
  const invalidate = useInvalidateTeam();
  return useMutation({ mutationFn: (id: string) => api<void>(`/team/invitations/${id}`, { method: 'DELETE' }), onSuccess: invalidate });
}

export function useChangeRole() {
  const invalidate = useInvalidateTeam();
  return useMutation({
    mutationFn: ({ userId, role }: { userId: string; role: TeamRole }) => api<void>(`/team/members/${userId}/role`, { method: 'PUT', body: { role } }),
    onSuccess: invalidate,
  });
}

export function useRemoveMember() {
  const invalidate = useInvalidateTeam();
  return useMutation({ mutationFn: (userId: string) => api<void>(`/team/members/${userId}`, { method: 'DELETE' }), onSuccess: invalidate });
}

/**
 * What the signed-in member may do (from their current role). The API enforces the same rules;
 * this only hides actions that would be refused. While loading, everything is allowed so owners
 * don't see buttons flicker.
 */
export function usePermissions() {
  const role = useAccount().data?.role;
  return {
    role,
    canEdit: role === undefined || role === 'Owner' || role === 'Editor',
    canPublish: role === undefined || role === 'Owner' || role === 'Editor',
    canManageTeam: role === 'Owner',
  };
}
