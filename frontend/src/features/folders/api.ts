'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';

/** Which list a folder organizes. */
export type FolderSection = 'Tours' | 'Media' | 'Posts';

export type Folder = { id: string; section: FolderSection; name: string; itemCount: number; createdAt: string };

/** The selected filter: a folder id, 'unfiled', or null for everything. */
export type FolderFilter = string | null;

export const folderKeys = { section: (section: FolderSection) => ['folders', section] as const };

/** The list each section's items come from (refreshed after a move). */
const ITEM_KEYS: Record<FolderSection, readonly string[]> = { Tours: ['tours'], Media: ['media'], Posts: ['posts'] };

export function useFolders(section: FolderSection) {
  return useQuery({ queryKey: folderKeys.section(section), queryFn: () => api<Folder[]>(`/folders?section=${section}`) });
}

function useInvalidate(section: FolderSection) {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: folderKeys.section(section) }),
      queryClient.invalidateQueries({ queryKey: ITEM_KEYS[section] }),
    ]);
}

export function useCreateFolder(section: FolderSection) {
  const invalidate = useInvalidate(section);
  return useMutation({
    mutationFn: (name: string) => api<Folder>('/folders', { method: 'POST', body: { section, name } }),
    onSuccess: invalidate,
  });
}

export function useRenameFolder(section: FolderSection) {
  const invalidate = useInvalidate(section);
  return useMutation({
    mutationFn: ({ id, name }: { id: string; name: string }) => api<Folder>(`/folders/${id}`, { method: 'PUT', body: { name } }),
    onSuccess: invalidate,
  });
}

export function useDeleteFolder(section: FolderSection) {
  const invalidate = useInvalidate(section);
  return useMutation({ mutationFn: (id: string) => api<void>(`/folders/${id}`, { method: 'DELETE' }), onSuccess: invalidate });
}

/** Moves items into a folder, or out of any folder with folderId null. */
export function useMoveToFolder(section: FolderSection) {
  const invalidate = useInvalidate(section);
  return useMutation({
    mutationFn: ({ itemIds, folderId }: { itemIds: string[]; folderId: string | null }) =>
      api<{ moved: number }>('/folders/move', { method: 'POST', body: { section, itemIds, folderId } }),
    onSuccess: invalidate,
  });
}

/** Keeps the selected folder in the address bar, so a reload or shared link opens the same folder. */
export function rememberFolder(filter: FolderFilter) {
  const url = new URL(window.location.href);
  if (filter) url.searchParams.set('folder', filter);
  else url.searchParams.delete('folder');
  window.history.replaceState(window.history.state, '', url);
}
