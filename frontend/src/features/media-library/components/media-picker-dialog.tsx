'use client';

import { Check, Images } from 'lucide-react';
import Link from 'next/link';
import { useState } from 'react';
import { EmptyState } from '@/components/empty-state';
import { Button, buttonVariants } from '@/components/ui/button';
import { Dialog, DialogBody, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import { FolderBar } from '@/features/folders/components/folders';
import type { FolderFilter } from '@/features/folders/api';
import { useMedia } from '../api';
import { MediaCard } from './media-card';

/** Pick specific library items for one campaign. An empty selection means "best matches from everything". */
export function MediaPickerDialog({
  open,
  selected,
  onClose,
  onConfirm,
}: {
  open: boolean;
  selected: string[];
  onClose: () => void;
  onConfirm: (ids: string[]) => void;
}) {
  return (
    <Dialog open={open} onOpenChange={(o) => !o && onClose()}>
      {/* Mounted per opening, so the selection starts from what the campaign has. */}
      {open && <PickerBody selected={selected} onClose={onClose} onConfirm={onConfirm} />}
    </Dialog>
  );
}

function PickerBody({ selected, onClose, onConfirm }: { selected: string[]; onClose: () => void; onConfirm: (ids: string[]) => void }) {
  const [folder, setFolder] = useState<FolderFilter>(null);
  const media = useMedia({ readyOnly: true, folder });
  const [picked, setPicked] = useState<string[]>(selected);

  const toggle = (id: string) => setPicked((p) => (p.includes(id) ? p.filter((x) => x !== id) : p.length < 60 ? [...p, id] : p));

  return (
      <DialogContent className="sm:max-w-3xl">
        <DialogHeader>
          <DialogTitle>Choose media for this campaign</DialogTitle>
          <DialogDescription>
            Pick the shots you want in these videos, or pick none to let AI choose the best matches from your whole library.
          </DialogDescription>
        </DialogHeader>
        <DialogBody>
        <FolderBar section="Media" value={folder} onChange={setFolder} canEdit={false} dnd={false} />
        {media.isPending && (
          <div className="grid grid-cols-3 gap-3 sm:grid-cols-4">
            {Array.from({ length: 8 }, (_, i) => (
              <Skeleton key={i} className="aspect-square rounded-xl" />
            ))}
          </div>
        )}
        {media.data?.length === 0 && (
          <EmptyState
            icon={Images}
            tone="sky"
            title={folder ? 'Nothing ready in this folder' : 'No ready media yet'}
            description={folder ? 'Pick another folder, or All.' : "Upload photos or clips first; they're ready to use a few seconds after upload."}
            action={
              <Link href="/media" className={buttonVariants({ variant: 'soft' })}>
                Open media library
              </Link>
            }
          />
        )}
        {!!media.data?.length && (
          <div className="grid grid-cols-3 gap-3 sm:grid-cols-4">
            {media.data.map((asset) => (
              <MediaCard key={asset.id} asset={asset} selectable selected={picked.includes(asset.id)} onToggle={(a) => toggle(a.id)} />
            ))}
          </div>
        )}

        </DialogBody>

        <DialogFooter className="items-center">
          <span className="mr-auto text-sm text-muted-foreground">{picked.length ? `${picked.length} selected` : 'AI picks from all'}</span>
          {picked.length > 0 && (
            <Button variant="ghost" onClick={() => setPicked([])}>
              Clear
            </Button>
          )}
          <Button onClick={() => (onConfirm(picked), onClose())}>
            <Check className="size-4" /> Use {picked.length ? 'these' : 'best matches'}
          </Button>
        </DialogFooter>
      </DialogContent>
  );
}
