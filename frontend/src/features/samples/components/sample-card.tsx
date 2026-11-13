'use client';

import { AlertTriangle, CheckCircle2, Loader2, RotateCcw, Trash2, Upload } from 'lucide-react';
import { useRef, useState } from 'react';
import { toast } from 'sonner';
import { ToneBadge } from '@/components/tone-badge';
import { Button } from '@/components/ui/button';
import { Textarea } from '@/components/ui/textarea';
import { errorMessage, isStorageFull } from '@/lib/api-client';
import { TONES } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { FORMAT_STYLE } from '@/features/library/components/post-badges';
import { FORMAT_LABELS, type PostFormat } from '@/features/library/types';
import { useDeleteSample, useRetrySample, useUpdateSampleCaption, useUploadSample } from '../api';
import { SAMPLE_RULES, type SamplePost, type SampleScope } from '../types';

type SampleCardProps = {
  format: PostFormat;
  sample: SamplePost | undefined;
  scope: SampleScope;
  canEdit: boolean;
  /** A new sample was stored (the builder keeps campaign samples' ids). */
  onUploaded?: (sample: SamplePost) => void;
  onRemoved?: () => void;
  className?: string;
};

/** One format's example post: upload, what the AI noticed, the example caption, replace or remove. */
export function SampleCard({ format, sample, scope, canEdit, onUploaded, onRemoved, className }: SampleCardProps) {
  const rules = SAMPLE_RULES[format];
  const style = FORMAT_STYLE[format];
  const Icon = style.icon;
  const upload = useUploadSample();
  const remove = useDeleteSample();
  const inputRef = useRef<HTMLInputElement>(null);
  const [caption, setCaption] = useState('');
  const [progress, setProgress] = useState<number | null>(null);

  const onFiles = (list: FileList) => {
    const files = [...list].slice(0, rules.max);
    if (files.length < rules.min) return toast.error(rules.hint);
    if (files.some((f) => f.size > rules.maxBytes)) return toast.error(rules.hint);
    setProgress(0);
    upload.mutate(
      { format, scope, files, exampleCaption: sample ? (sample.exampleCaption ?? undefined) : caption, onProgress: setProgress },
      {
        onSuccess: (created) => (setProgress(null), setCaption(''), onUploaded?.(created), toast.success('Sample added. The AI is reading it…')),
        onError: (e) => (setProgress(null), toast.error(isStorageFull(e) ? 'Storage is full.' : errorMessage(e))),
      },
    );
  };

  return (
    <section className={cn('flex flex-col gap-3 rounded-2xl border bg-card p-4', className)} aria-label={`${FORMAT_LABELS[format]} sample`}>
      <header className="flex items-center gap-2">
        <span className={cn('flex size-8 items-center justify-center rounded-lg', TONES[style.tone].soft)}>
          <Icon className="size-4" />
        </span>
        <h3 className="font-medium">{FORMAT_LABELS[format]}</h3>
        {sample && <SampleStatusBadge sample={sample} />}
      </header>

      {sample ? <SamplePreview sample={sample} /> : (
        <p className="text-sm text-muted-foreground">No sample yet. {rules.hint}</p>
      )}

      {sample?.status === 'Ready' && sample.styleNotes && (
        <div className="space-y-2 rounded-xl bg-muted/60 p-3 text-xs">
          <p className="font-medium text-foreground">What the AI will aim for</p>
          <p className="whitespace-pre-line text-muted-foreground">{sample.styleNotes}</p>
          <div className="flex flex-wrap gap-1">
            {sample.textDensity && <ToneBadge tone="sky">{sample.textDensity === 'Minimal' ? 'Little text' : sample.textDensity === 'Heavy' ? 'Lots of text' : 'Some text'}</ToneBadge>}
            {sample.pace && <ToneBadge tone="violet">{sample.pace} pace</ToneBadge>}
            {sample.musicMood && <ToneBadge tone="coral">{sample.musicMood} music</ToneBadge>}
          </div>
        </div>
      )}
      {sample?.status === 'Failed' && <FailedNote sample={sample} canEdit={canEdit} />}

      {sample ? (
        <CaptionEditor key={`${sample.id}:${sample.exampleCaption ?? ''}`} sample={sample} canEdit={canEdit} />
      ) : (
        canEdit && (
          <Textarea
            rows={3}
            maxLength={2200}
            value={caption}
            onChange={(e) => setCaption(e.target.value)}
            placeholder="Optional: paste the caption that went with it, so the AI can match its voice."
            aria-label={`Example caption for the ${FORMAT_LABELS[format].toLowerCase()} sample`}
          />
        )
      )}

      {canEdit && (
        <div className="mt-auto flex flex-wrap items-center gap-2">
          <Button type="button" variant={sample ? 'soft' : 'default'} size="sm" disabled={progress !== null} onClick={() => inputRef.current?.click()}>
            {progress !== null ? <Loader2 className="size-3.5 animate-spin" /> : <Upload className="size-3.5" />}
            {progress !== null ? `Uploading ${Math.round(progress * 100)}%` : sample ? 'Replace' : rules.max > 1 ? 'Choose images' : format === 'Reel' ? 'Choose a video' : 'Choose an image'}
          </Button>
          {sample && (
            <Button
              type="button"
              variant="ghost"
              size="sm"
              className="ml-auto text-muted-foreground hover:text-destructive"
              disabled={remove.isPending}
              onClick={() => {
                if (!window.confirm(`Remove this ${FORMAT_LABELS[format].toLowerCase()} sample?`)) return;
                remove.mutate(sample.id, { onSuccess: () => (onRemoved?.(), toast.success('Sample removed.')), onError: (e) => toast.error(errorMessage(e)) });
              }}
            >
              <Trash2 className="size-3.5" /> Remove
            </Button>
          )}
          <input
            ref={inputRef}
            type="file"
            hidden
            accept={rules.accept}
            multiple={rules.max > 1}
            onChange={(e) => {
              if (e.target.files?.length) onFiles(e.target.files);
              e.target.value = '';
            }}
          />
        </div>
      )}
    </section>
  );
}

export function SampleStatusBadge({ sample }: { sample: SamplePost }) {
  if (sample.status === 'Analyzing')
    return (
      <ToneBadge tone="amber" icon={Loader2} className="ml-auto [&_svg]:animate-spin">
        Reading…
      </ToneBadge>
    );
  if (sample.status === 'Failed')
    return (
      <ToneBadge tone="coral" icon={AlertTriangle} className="ml-auto">
        Couldn’t read
      </ToneBadge>
    );
  return (
    <ToneBadge tone="emerald" icon={CheckCircle2} className="ml-auto">
      Ready
    </ToneBadge>
  );
}

export function SamplePreview({ sample, compact = false }: { sample: SamplePost; compact?: boolean }) {
  const first = sample.files[0];
  if (!first) return null;
  const tall = sample.format === 'Reel' || sample.format === 'Story';
  if (first.contentType.startsWith('video/'))
    return (
      <video
        src={first.url}
        controls={!compact}
        muted
        playsInline
        preload="metadata"
        className={cn('w-full rounded-xl bg-black object-contain', compact ? 'h-20' : 'max-h-72')}
      />
    );
  return (
    <div className={cn('flex gap-1.5 overflow-x-auto', compact && 'h-20')}>
      {sample.files.map((f, i) => (
        // eslint-disable-next-line @next/next/no-img-element -- our own media host
        <img
          key={f.url}
          src={f.url}
          alt={`Sample ${sample.files.length > 1 ? `slide ${i + 1}` : 'image'}`}
          className={cn('shrink-0 rounded-lg bg-muted object-cover', compact ? 'h-20 w-16' : sample.files.length > 1 ? 'h-40 w-32' : tall ? 'max-h-72 w-auto' : 'max-h-64 w-auto')}
        />
      ))}
    </div>
  );
}

function FailedNote({ sample, canEdit }: { sample: SamplePost; canEdit: boolean }) {
  const retry = useRetrySample();
  return (
    <div className="flex flex-wrap items-center gap-2 rounded-xl bg-coral-50 p-3 text-xs text-coral-800 dark:bg-coral-400/10 dark:text-coral-200">
      <span className="flex-1">{sample.error ?? 'We couldn’t read this sample.'}</span>
      {canEdit && (
        <Button type="button" variant="outline" size="xs" disabled={retry.isPending} onClick={() => retry.mutate(sample.id, { onError: (e) => toast.error(errorMessage(e)) })}>
          <RotateCcw className="size-3" /> Try again
        </Button>
      )}
    </div>
  );
}

function CaptionEditor({ sample, canEdit }: { sample: SamplePost; canEdit: boolean }) {
  const update = useUpdateSampleCaption();
  const [value, setValue] = useState(sample.exampleCaption ?? '');
  if (!canEdit)
    return sample.exampleCaption ? <p className="line-clamp-4 text-xs whitespace-pre-line text-muted-foreground">“{sample.exampleCaption}”</p> : null;
  return (
    <Textarea
      rows={3}
      maxLength={2200}
      value={value}
      onChange={(e) => setValue(e.target.value)}
      onBlur={() => {
        const next = value.trim() || null;
        if (next === (sample.exampleCaption ?? null)) return;
        update.mutate({ id: sample.id, exampleCaption: next }, { onSuccess: () => toast.success('Example caption saved.'), onError: (e) => toast.error(errorMessage(e)) });
      }}
      placeholder="Optional: the caption that went with it, so the AI can match its voice."
      aria-label="Example caption"
    />
  );
}
