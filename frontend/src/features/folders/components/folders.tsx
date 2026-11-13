'use client';

import {
  DndContext,
  DragOverlay,
  PointerSensor,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
  type DragEndEvent,
  type DragStartEvent,
} from '@dnd-kit/core';
import { Check, Folder as FolderIcon, FolderInput, FolderMinus, FolderOpen, FolderPlus, Inbox, Layers, MoreHorizontal, Pencil, Trash2 } from 'lucide-react';
import { useSearchParams } from 'next/navigation';
import { useState, type ReactNode } from 'react';
import { toast } from 'sonner';
import { Button } from '@/components/ui/button';
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu';
import { Input } from '@/components/ui/input';
import { errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import {
  rememberFolder,
  useCreateFolder,
  useDeleteFolder,
  useFolders,
  useMoveToFolder,
  useRenameFolder,
  type Folder,
  type FolderFilter,
  type FolderSection,
} from '../api';

/** Selected folder, started from the page's `?folder=` and kept in the address bar (the page wraps this in Suspense). */
export function useFolderFilter() {
  const initial = useSearchParams().get('folder') || null;
  const [filter, setFilter] = useState<FolderFilter>(initial);
  return [filter, (next: FolderFilter) => (setFilter(next), rememberFolder(next))] as const;
}

// ── Drag and drop: cards are draggable, folder chips are drop targets ────────

type DropData = { folderId: string | null };

/**
 * Wraps a page's folder bar and grid. Dropping a card on a folder chip (or on "Unfiled") moves it.
 * A 6 px drag threshold keeps clicks on the cards working.
 */
export function FolderDnd({ section, enabled, children }: { section: FolderSection; enabled: boolean; children: ReactNode }) {
  const move = useMoveToFolder(section);
  const folders = useFolders(section);
  const [dragging, setDragging] = useState<string | null>(null);
  // Pointer only: keyboard users move items with the cards' "Move to folder" menu (a keyboard drag
  // sensor would also catch Enter/Space pressed on the buttons inside each card).
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 6 } }));

  if (!enabled) return <>{children}</>;

  const onDragStart = (e: DragStartEvent) => setDragging((e.active.data.current as { label?: string } | undefined)?.label ?? 'Item');
  const onDragEnd = ({ active, over }: DragEndEvent) => {
    setDragging(null);
    const target = over?.data.current as DropData | undefined;
    const current = (active.data.current as { folderId?: string | null } | undefined)?.folderId ?? null;
    if (!target || target.folderId === current) return;
    const name = target.folderId ? folders.data?.find((f) => f.id === target.folderId)?.name : null;
    move.mutate(
      { itemIds: [String(active.id)], folderId: target.folderId },
      { onSuccess: () => toast.success(name ? `Moved to ${name}.` : 'Removed from its folder.'), onError: (err) => toast.error(errorMessage(err)) },
    );
  };

  return (
    <DndContext sensors={sensors} onDragStart={onDragStart} onDragEnd={onDragEnd} onDragCancel={() => setDragging(null)}>
      {children}
      <DragOverlay dropAnimation={null}>
        {dragging && (
          <span className="inline-flex max-w-60 items-center gap-1.5 rounded-full bg-primary px-3 py-1.5 text-sm font-medium text-primary-foreground shadow-lg">
            <FolderInput className="size-4 shrink-0" /> <span className="truncate">{dragging}</span>
          </span>
        )}
      </DragOverlay>
    </DndContext>
  );
}

/** Makes a card draggable onto folders (only inside an enabled FolderDnd). */
export function DraggableItem({ id, label, folderId, enabled, children, className }: { id: string; label: string; folderId: string | null; enabled: boolean; children: ReactNode; className?: string }) {
  const { listeners, setNodeRef, isDragging } = useDraggable({ id, data: { label, folderId }, disabled: !enabled });
  return (
    <div ref={setNodeRef} {...(enabled ? listeners : {})} className={cn(enabled && 'cursor-grab touch-manipulation', isDragging && 'opacity-40', className)}>
      {children}
    </div>
  );
}

// ── The folder bar ───────────────────────────────────────────────────────────

const chip = 'inline-flex max-w-56 items-center gap-1.5 rounded-full border px-3 py-1 text-sm font-medium transition-colors';

function DropChip({ folderId, droppable, children }: { folderId: string | null; droppable: boolean; children: (isOver: boolean) => ReactNode }) {
  const { setNodeRef, isOver } = useDroppable({ id: `folder:${folderId ?? 'unfiled'}`, data: { folderId } satisfies DropData, disabled: !droppable });
  return <div ref={setNodeRef}>{children(isOver)}</div>;
}

/**
 * All · Unfiled · each folder · New folder. Owners/editors can add, rename and delete folders
 * (deleting keeps the items: they become unfiled) and drop cards on a chip to move them.
 */
export function FolderBar({ section, value, onChange, canEdit, dnd = true }: { section: FolderSection; value: FolderFilter; onChange: (filter: FolderFilter) => void; canEdit: boolean; dnd?: boolean }) {
  const folders = useFolders(section);
  const create = useCreateFolder(section);
  const [adding, setAdding] = useState(false);
  const [renaming, setRenaming] = useState<string | null>(null);

  const submitNew = (name: string) => {
    if (!name.trim()) return setAdding(false);
    create.mutate(name, {
      onSuccess: (f) => (setAdding(false), onChange(f.id), toast.success(`Folder “${f.name}” created.`)),
      onError: (e) => toast.error(errorMessage(e)),
    });
  };

  return (
    <nav aria-label="Folders" className="mb-4 flex flex-wrap items-center gap-2">
      <button type="button" aria-pressed={value === null} onClick={() => onChange(null)} className={cn(chip, value === null ? 'border-transparent bg-foreground text-background' : 'bg-card hover:bg-muted')}>
        <Layers className="size-3.5" /> All
      </button>
      <DropChip folderId={null} droppable={dnd && canEdit}>
        {(isOver) => (
          <button
            type="button"
            aria-pressed={value === 'unfiled'}
            onClick={() => onChange('unfiled')}
            className={cn(chip, value === 'unfiled' ? 'border-transparent bg-foreground text-background' : 'bg-card hover:bg-muted', isOver && 'ring-2 ring-primary')}
          >
            <Inbox className="size-3.5" /> Unfiled
          </button>
        )}
      </DropChip>
      {folders.data?.map((f) =>
        renaming === f.id ? (
          <RenameInput key={f.id} folder={f} section={section} onDone={() => setRenaming(null)} />
        ) : (
          <FolderChip key={f.id} folder={f} section={section} selected={value === f.id} onSelect={() => onChange(f.id)} canEdit={canEdit} droppable={dnd && canEdit} onRename={() => setRenaming(f.id)} onDeleted={() => value === f.id && onChange(null)} />
        ),
      )}
      {canEdit &&
        (adding ? (
          <NameInput placeholder="Folder name" busy={create.isPending} onSubmit={submitNew} onCancel={() => setAdding(false)} />
        ) : (
          <Button type="button" variant="ghost" size="sm" onClick={() => setAdding(true)}>
            <FolderPlus className="size-4" /> New folder
          </Button>
        ))}
    </nav>
  );
}

function FolderChip({ folder, section, selected, onSelect, canEdit, droppable, onRename, onDeleted }: { folder: Folder; section: FolderSection; selected: boolean; onSelect: () => void; canEdit: boolean; droppable: boolean; onRename: () => void; onDeleted: () => void }) {
  const remove = useDeleteFolder(section);
  return (
    <DropChip folderId={folder.id} droppable={droppable}>
      {(isOver) => (
        <span className={cn(chip, 'p-0', selected ? 'border-transparent bg-primary text-primary-foreground' : 'bg-card', isOver && 'ring-2 ring-primary')}>
          <button type="button" aria-pressed={selected} onClick={onSelect} className={cn('inline-flex min-w-0 items-center gap-1.5 rounded-full py-1 pl-3', canEdit ? 'pr-1' : 'pr-3', !selected && 'hover:text-primary')}>
            {selected ? <FolderOpen className="size-3.5 shrink-0" /> : <FolderIcon className="size-3.5 shrink-0" />}
            <span className="truncate">{folder.name}</span>
            <span className="text-xs opacity-70 tabular-nums">{folder.itemCount}</span>
          </button>
          {canEdit && (
            <DropdownMenu>
              <DropdownMenuTrigger render={<button type="button" aria-label={`Folder options for ${folder.name}`} className="mr-1 rounded-full p-1 hover:bg-black/10" />}>
                <MoreHorizontal className="size-3.5" />
              </DropdownMenuTrigger>
              <DropdownMenuContent>
                <DropdownMenuItem onClick={onRename}>
                  <Pencil /> Rename
                </DropdownMenuItem>
                <DropdownMenuItem
                  variant="destructive"
                  onClick={() => {
                    if (!window.confirm(`Delete the folder “${folder.name}”? The ${folder.itemCount === 1 ? 'item' : 'items'} in it stay, unfiled.`)) return;
                    remove.mutate(folder.id, { onSuccess: () => (onDeleted(), toast.success('Folder deleted.')), onError: (e) => toast.error(errorMessage(e)) });
                  }}
                >
                  <Trash2 /> Delete folder
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          )}
        </span>
      )}
    </DropChip>
  );
}

function RenameInput({ folder, section, onDone }: { folder: Folder; section: FolderSection; onDone: () => void }) {
  const rename = useRenameFolder(section);
  return (
    <NameInput
      initial={folder.name}
      placeholder="Folder name"
      busy={rename.isPending}
      onCancel={onDone}
      onSubmit={(name) => {
        if (!name.trim() || name.trim() === folder.name) return onDone();
        rename.mutate({ id: folder.id, name }, { onSuccess: onDone, onError: (e) => toast.error(errorMessage(e)) });
      }}
    />
  );
}

function NameInput({ initial = '', placeholder, busy, onSubmit, onCancel }: { initial?: string; placeholder: string; busy: boolean; onSubmit: (name: string) => void; onCancel: () => void }) {
  const [name, setName] = useState(initial);
  return (
    <form className="flex items-center gap-1" onSubmit={(e) => (e.preventDefault(), onSubmit(name))}>
      <Input
        autoFocus
        value={name}
        maxLength={80}
        placeholder={placeholder}
        aria-label={placeholder}
        disabled={busy}
        className="h-8 w-44"
        onChange={(e) => setName(e.target.value)}
        onKeyDown={(e) => e.key === 'Escape' && onCancel()}
        onBlur={() => !busy && onSubmit(name)}
      />
    </form>
  );
}

// ── Move to folder (card menu) ───────────────────────────────────────────────

/** "Move to folder" menu for one item's card. */
export function MoveToFolderMenu({ section, itemId, folderId, className }: { section: FolderSection; itemId: string; folderId: string | null; className?: string }) {
  const folders = useFolders(section);
  const move = useMoveToFolder(section);
  const moveTo = (target: Folder | null) =>
    move.mutate(
      { itemIds: [itemId], folderId: target?.id ?? null },
      { onSuccess: () => toast.success(target ? `Moved to ${target.name}.` : 'Removed from its folder.'), onError: (e) => toast.error(errorMessage(e)) },
    );

  return (
    <DropdownMenu>
      <DropdownMenuTrigger render={<Button type="button" variant="ghost" size="icon-sm" aria-label="Move to folder" className={className} />}>
        <FolderInput className="size-4" />
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuLabel>Move to folder</DropdownMenuLabel>
        {folders.data?.length === 0 && <p className="px-2 py-1.5 text-xs text-muted-foreground">No folders yet. Create one with New folder.</p>}
        {folders.data?.map((f) => (
          <DropdownMenuItem key={f.id} disabled={f.id === folderId} onClick={() => moveTo(f)}>
            <FolderIcon /> <span className="truncate">{f.name}</span>
            {f.id === folderId && <Check className="ml-auto" />}
          </DropdownMenuItem>
        ))}
        {folderId && (
          <>
            <DropdownMenuSeparator />
            <DropdownMenuItem onClick={() => moveTo(null)}>
              <FolderMinus /> Remove from folder
            </DropdownMenuItem>
          </>
        )}
      </DropdownMenuContent>
    </DropdownMenu>
  );
}
