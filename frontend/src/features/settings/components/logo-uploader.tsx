'use client';

import { ImageUp, Trash2 } from 'lucide-react';
import { useRef, useState, type DragEvent } from 'react';
import { toast } from 'sonner';
import { Button } from '@/components/ui/button';
import { errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { useRemoveLogo, useUploadLogo } from '../api';

const ACCEPT = ['image/png', 'image/jpeg', 'image/webp'];
const MAX_BYTES = 2 * 1024 * 1024;

/** Drag-and-drop / click-to-pick logo upload with a preview of the current logo. */
export function LogoUploader({ logoUrl, agencyName }: { logoUrl: string | null; agencyName: string }) {
  const input = useRef<HTMLInputElement>(null);
  const [dragging, setDragging] = useState(false);
  const upload = useUploadLogo();
  const remove = useRemoveLogo();
  const busy = upload.isPending || remove.isPending;

  const send = (file: File | undefined) => {
    if (!file) return;
    // Quick client-side checks for instant feedback; the API re-validates (by file content).
    if (!ACCEPT.includes(file.type)) return toast.error('Use a PNG, JPEG or WebP image.');
    if (file.size > MAX_BYTES) return toast.error('The logo must be 2 MB or smaller.');
    upload.mutate(file, {
      onSuccess: () => toast.success('Logo updated.'),
      onError: (error) => toast.error(errorMessage(error)),
    });
  };

  const onDrop = (event: DragEvent) => {
    event.preventDefault();
    setDragging(false);
    send(event.dataTransfer.files[0]);
  };

  return (
    <div className="flex flex-col gap-4 sm:flex-row sm:items-center">
      <div
        onDragOver={(e) => {
          e.preventDefault();
          setDragging(true);
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        className={cn(
          'flex h-28 w-full shrink-0 items-center justify-center rounded-xl border border-dashed bg-[repeating-conic-gradient(var(--muted)_0_25%,transparent_0_50%)] bg-[length:16px_16px] p-3 sm:w-48',
          dragging && 'border-primary bg-primary/5',
        )}
      >
        {logoUrl ? (
          // User-supplied image from our media host; next/image would need every origin whitelisted.
          // eslint-disable-next-line @next/next/no-img-element
          <img src={logoUrl} alt={`${agencyName} logo`} className="max-h-full max-w-full object-contain" />
        ) : (
          <span className="text-center text-sm font-semibold text-muted-foreground">{agencyName}</span>
        )}
      </div>
      <div className="space-y-2">
        <div className="flex flex-wrap gap-2">
          <Button type="button" variant="outline" disabled={busy} onClick={() => input.current?.click()}>
            <ImageUp className="size-4" /> {upload.isPending ? 'Uploading…' : logoUrl ? 'Replace logo' : 'Upload logo'}
          </Button>
          {logoUrl && (
            <Button
              type="button"
              variant="ghost"
              disabled={busy}
              onClick={() => remove.mutate(undefined, { onSuccess: () => toast.success('Logo removed.'), onError: (e) => toast.error(errorMessage(e)) })}
            >
              <Trash2 className="size-4" /> Remove
            </Button>
          )}
        </div>
        <p className="text-sm text-muted-foreground">
          PNG, JPEG or WebP up to 2 MB — drop it on the box or click upload. Transparent PNGs look best; any shape is
          scaled to fit. Without a logo, your agency name is shown instead.
        </p>
        <input
          ref={input}
          type="file"
          accept={ACCEPT.join(',')}
          className="sr-only"
          aria-label="Logo file"
          onChange={(e) => {
            send(e.target.files?.[0]);
            e.target.value = ''; // allow re-selecting the same file
          }}
        />
      </div>
    </div>
  );
}
