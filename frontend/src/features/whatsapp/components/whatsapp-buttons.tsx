'use client';

import { Loader2, MessageCircle, Share2 } from 'lucide-react';
import { useRef, useState } from 'react';
import { toast } from 'sonner';
import { Button } from '@/components/ui/button';
import { errorMessage } from '@/lib/api-client';
import type { Post } from '@/features/library/types';
import { fetchWhatsAppLink, useWhatsAppSettings } from '../api';

type ButtonProps = { size?: 'sm' | 'default'; variant?: 'outline' | 'soft' | 'ghost' };

/** "Copy WhatsApp link": a tap-to-chat link naming the post's tour. Hidden while chat links are off. */
export function WhatsAppLinkButton({ kind, id, size = 'default', variant = 'outline' }: { kind: 'posts' | 'tours'; id: string } & ButtonProps) {
  const settings = useWhatsAppSettings();
  const [busy, setBusy] = useState(false);
  if (!settings.data?.linksEnabled) return null;

  const onCopy = async () => {
    setBusy(true);
    try {
      const link = await fetchWhatsAppLink(kind, id);
      if (!link.available || !link.url) return void toast.info(link.reason ?? 'No WhatsApp link for this one.');
      await navigator.clipboard.writeText(link.url);
      toast.success('WhatsApp link copied.', { description: link.message ?? undefined });
    } catch (e) {
      toast.error(errorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Button type="button" variant={variant} size={size} disabled={busy} onClick={onCopy}>
      {busy ? <Loader2 className="size-4 animate-spin" /> : <MessageCircle className="size-4 text-emerald-600" />} Copy WhatsApp link
    </Button>
  );
}

const fileName = (post: Post, blob: Blob) => {
  const base = post.campaignTitle.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'tour';
  const ext = blob.type.includes('mp4') || post.format === 'Reel' ? 'mp4' : blob.type.includes('png') ? 'png' : 'jpg';
  return `${base}-${post.format.toLowerCase()}.${ext}`;
};

/**
 * "Share to WhatsApp Status" on Stories and Reels. WhatsApp has no way to post to Status from a
 * website, so on a phone this opens the system share sheet (pick WhatsApp → My status); elsewhere
 * the file downloads. The file is fetched when the pointer reaches the button, because iPhones only
 * allow sharing right after the tap.
 */
export function ShareToStatusButton({ post, size = 'default', variant = 'outline' }: { post: Post } & ButtonProps) {
  const settings = useWhatsAppSettings();
  const file = useRef<Promise<File> | null>(null);
  const [busy, setBusy] = useState(false);
  const media = post.assets.find((a) => a.role !== 'Thumbnail');
  if (!settings.data?.statusShareEnabled || !media || (post.format !== 'Story' && post.format !== 'Reel')) return null;

  const load = () =>
    (file.current ??= fetch(media.url)
      .then((r) => {
        if (!r.ok) throw new Error('The file couldn’t be loaded. Try again.');
        return r.blob();
      })
      .then((blob) => new File([blob], fileName(post, blob), { type: blob.type || (post.format === 'Reel' ? 'video/mp4' : 'image/jpeg') }))
      .catch((e) => {
        file.current = null;
        throw e;
      }));

  const download = (f: File) => {
    const url = URL.createObjectURL(f);
    const a = document.createElement('a');
    a.href = url;
    a.download = f.name;
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 10_000);
    toast.success('Downloaded.', { description: 'Send it to your phone, then post it to your WhatsApp Status.' });
  };

  const onShare = async () => {
    setBusy(true);
    try {
      const f = await load();
      if (navigator.canShare?.({ files: [f] })) {
        try {
          await navigator.share({ files: [f], title: post.campaignTitle });
        } catch (e) {
          // Closing the share sheet isn't an error; anything else falls back to a download.
          if ((e as DOMException)?.name !== 'AbortError') download(f);
        }
      } else {
        download(f);
      }
    } catch (e) {
      toast.error(errorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  const warm = () => void load().catch(() => undefined);
  return (
    <Button type="button" variant={variant} size={size} disabled={busy} onPointerEnter={warm} onFocus={warm} onTouchStart={warm} onClick={onShare}>
      {busy ? <Loader2 className="size-4 animate-spin" /> : <Share2 className="size-4 text-emerald-600" />} Share to WhatsApp Status
    </Button>
  );
}
