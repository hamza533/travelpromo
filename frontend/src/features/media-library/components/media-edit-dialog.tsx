'use client';

import { Plus, Save, Sparkles, X } from 'lucide-react';
import { useState } from 'react';
import { toast } from 'sonner';
import { Button } from '@/components/ui/button';
import { Dialog, DialogBody, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Field, FieldDescription, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { errorMessage } from '@/lib/api-client';
import { useUpdateMedia } from '../api';
import type { MediaAsset } from '../types';

const normalize = (tag: string) => tag.trim().replace(/^#+/, '').toLowerCase().replace(/\s+/g, ' ').slice(0, 30);

/** Title + tags. AI suggestions can be adopted with one click (they then count as your own tags). */
export function MediaEditDialog({ asset, onClose }: { asset: MediaAsset | null; onClose: () => void }) {
  return (
    <Dialog open={asset !== null} onOpenChange={(o) => !o && onClose()}>
      {/* Keyed so the form state starts from each asset's saved values. */}
      {asset && <EditForm key={asset.id} asset={asset} onClose={onClose} />}
    </Dialog>
  );
}

function EditForm({ asset, onClose }: { asset: MediaAsset; onClose: () => void }) {
  const update = useUpdateMedia();
  const [title, setTitle] = useState(asset.title);
  const [tags, setTags] = useState<string[]>(asset.tags);
  const [draft, setDraft] = useState('');

  const addTag = (raw: string) => {
    const tag = normalize(raw);
    if (tag && !tags.includes(tag) && tags.length < 20) setTags((t) => [...t, tag]);
  };

  const commitDraft = () => {
    draft.split(',').forEach(addTag);
    setDraft('');
  };

  const onSave = () => {
    if (!title.trim()) return;
    const pending = draft.split(',').map(normalize).filter((t) => t && !tags.includes(t));
    update.mutate(
      { id: asset.id, title: title.trim(), tags: [...tags, ...pending].slice(0, 20) },
      { onSuccess: () => (toast.success('Saved.'), onClose()), onError: (e) => toast.error(errorMessage(e)) },
    );
  };

  const suggestions = asset.aiTags.filter((t) => !tags.includes(t));

  return (
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>Edit media</DialogTitle>
          <DialogDescription>Good tags help pick the right shot for each scene of a video.</DialogDescription>
        </DialogHeader>
        <DialogBody>

        {(
          <div className="space-y-4">
            <div className="overflow-hidden rounded-xl bg-black">
              {asset.type === 'Video' ? (
                <video src={asset.url} poster={asset.posterUrl ?? undefined} controls muted playsInline className="max-h-64 w-full object-contain">
                  <track kind="captions" />
                </video>
              ) : (
                // eslint-disable-next-line @next/next/no-img-element -- our own media host
                <img src={asset.url} alt={asset.title} className="max-h-64 w-full object-contain" />
              )}
            </div>
            {asset.aiDescription && (
              <p className="flex gap-2 rounded-lg bg-sky-50 p-2.5 text-xs text-sky-900 dark:bg-sky-400/10 dark:text-sky-200">
                <Sparkles className="mt-0.5 size-3.5 shrink-0" aria-hidden="true" /> {asset.aiDescription}
              </p>
            )}

            <Field>
              <FieldLabel htmlFor="media-title">Title</FieldLabel>
              <Input id="media-title" value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} />
            </Field>

            <Field>
              <FieldLabel htmlFor="media-tags">Your tags</FieldLabel>
              <div className="flex flex-wrap gap-1.5">
                {tags.map((tag) => (
                  <span key={tag} className="inline-flex items-center gap-1 rounded-full bg-teal-100 py-0.5 pr-1 pl-2.5 text-xs font-medium text-teal-800 dark:bg-teal-400/15 dark:text-teal-300">
                    {tag}
                    <button type="button" aria-label={`Remove ${tag}`} onClick={() => setTags((t) => t.filter((x) => x !== tag))} className="rounded-full p-0.5 hover:bg-teal-200 dark:hover:bg-teal-400/25">
                      <X className="size-3" />
                    </button>
                  </span>
                ))}
              </div>
              <Input
                id="media-tags"
                value={draft}
                placeholder="lake, sunrise, jeep safari"
                onChange={(e) => setDraft(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' || e.key === ',') {
                    e.preventDefault();
                    commitDraft();
                  }
                }}
                onBlur={commitDraft}
              />
              <FieldDescription>Press Enter or comma to add. Up to 20.</FieldDescription>
            </Field>

            {suggestions.length > 0 && (
              <div className="space-y-1.5">
                <p className="flex items-center gap-1 text-xs font-medium text-muted-foreground">
                  <Sparkles className="size-3.5 text-sky-500" aria-hidden="true" /> AI suggestions — click to add
                </p>
                <div className="flex flex-wrap gap-1.5">
                  {suggestions.map((tag) => (
                    <button
                      key={tag}
                      type="button"
                      onClick={() => addTag(tag)}
                      className="inline-flex items-center gap-1 rounded-full bg-sky-100 px-2.5 py-0.5 text-xs font-medium text-sky-800 hover:bg-sky-200 dark:bg-sky-400/15 dark:text-sky-300 dark:hover:bg-sky-400/25"
                    >
                      <Plus className="size-3" /> {tag}
                    </button>
                  ))}
                </div>
              </div>
            )}
          </div>
        )}

        </DialogBody>

        <DialogFooter>
          <Button variant="ghost" onClick={onClose}>
            Cancel
          </Button>
          <Button onClick={onSave} disabled={update.isPending || !title.trim()}>
            <Save className="size-4" /> {update.isPending ? 'Saving…' : 'Save'}
          </Button>
        </DialogFooter>
      </DialogContent>
  );
}
