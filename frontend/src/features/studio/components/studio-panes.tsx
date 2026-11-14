'use client';

import { Blend, Check, CircleDollarSign, Images, Library, ListChecks, Upload, Wand2, type LucideIcon } from 'lucide-react';
import Link from 'next/link';
import { useState, type ReactNode } from 'react';
import { Button, buttonVariants } from '@/components/ui/button';
import { IconTile } from '@/components/ui/icon-tile';
import { useMedia } from '@/features/media-library/api';
import { MediaPickerDialog } from '@/features/media-library/components/media-picker-dialog';
import { NativeSelect } from '@/components/native-select';
import { useFolders } from '@/features/folders/api';
import type { SourcingMode } from '@/features/media-library/types';
import { usd, useAiVideoUsage, type AiVideoUsage } from '@/features/settings/api';
import { TONES, type Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { FORMAT_STYLE } from '@/features/library/components/post-badges';
import { FORMAT_LABELS, type PostFormat } from '@/features/library/types';

/** The studio's three-column frame: brief/media left, preview center, inspector right. */
export function StudioFrame({ left, center, right }: { left: ReactNode; center: ReactNode; right: ReactNode }) {
  return (
    <div className="grid items-start gap-4 lg:grid-cols-[15rem_minmax(0,1fr)] xl:grid-cols-[16rem_minmax(0,1fr)_20rem]">
      <div className="space-y-4 lg:sticky lg:top-6">{left}</div>
      <div className="min-w-0">{center}</div>
      <div className="space-y-4 lg:col-span-2 xl:sticky xl:top-6 xl:col-span-1">{right}</div>
    </div>
  );
}

export function Pane({ title, icon, tone, children, className }: { title: string; icon: LucideIcon; tone: Tone; children: ReactNode; className?: string }) {
  return (
    <section className={cn('rounded-2xl border bg-card p-4', className)} aria-label={title}>
      <h2 className="mb-3 flex items-center gap-2 text-sm font-semibold">
        <IconTile icon={icon} tone={tone} size="sm" />
        {title}
      </h2>
      {children}
    </section>
  );
}

export const SOURCES: { mode: SourcingMode; label: string; hint: string; icon: LucideIcon; tone: Tone }[] = [
  { mode: 'StockOnly', label: 'Stock footage', hint: 'Royalty-free, no cost', icon: Library, tone: 'teal' },
  { mode: 'UserOnly', label: 'My media', hint: 'Your uploads only', icon: Images, tone: 'sky' },
  { mode: 'HybridBlend', label: 'Blend', hint: 'Yours first, stock fills gaps', icon: Blend, tone: 'violet' },
  { mode: 'AiGenerated', label: 'AI-generated', hint: 'AI clips open each video · paid', icon: Wand2, tone: 'coral' },
];

/** "My media only" needs at least this many ready items (mirrors the API). */
export const MIN_USER_ONLY = 3;

type SourcingProps = {
  mode: SourcingMode;
  /** Omit to render read-only (the studio shows what a campaign used). */
  onChange?: (mode: SourcingMode) => void;
  pinned?: string[];
  onPinnedChange?: (ids: string[]) => void;
  /** Media-library folder to draw from (null = whole library); picked items win over it. */
  folderId?: string | null;
  onFolderChange?: (folderId: string | null) => void;
};

/** Where video footage comes from: stock, the agency's own media library, or a blend of both. */
export function SourcingPane({ mode, onChange, pinned = [], onPinnedChange, folderId = null, onFolderChange }: SourcingProps) {
  const interactive = !!onChange;
  const ready = useMedia({ readyOnly: true, folder: folderId }, { enabled: interactive });
  const folders = useFolders('Media');
  const folderName = folders.data?.find((f) => f.id === folderId)?.name;
  const readyCount = ready.data?.length;
  const [picking, setPicking] = useState(false);
  const usable = pinned.length || readyCount || 0;
  const tooFew = mode === 'UserOnly' && readyCount !== undefined && usable < MIN_USER_ONLY;
  const ai = useAiVideoUsage(interactive);
  // Offered only once an owner/editor switched it on in Preferences; the API enforces the same.
  const aiUnavailable = interactive && (!ai.data?.allowed || ai.data.clipsPerRound === 0);

  return (
    <Pane title="Footage" icon={Images} tone="sky">
      <div className="space-y-2" role="radiogroup" aria-label="Footage source">
        {SOURCES.filter((s) => (interactive ? s.mode !== 'AiGenerated' || ai.data?.allowed || mode === 'AiGenerated' : s.mode === mode)).map((s) => {
          const selected = s.mode === mode;
          const disabled = !interactive || (s.mode === 'AiGenerated' && aiUnavailable && !selected);
          return (
            <button
              key={s.mode}
              type="button"
              role="radio"
              aria-checked={selected}
              disabled={disabled}
              onClick={() => onChange?.(s.mode)}
              className={cn(
                'flex w-full items-center gap-2.5 rounded-xl border p-2 text-left text-sm transition-colors disabled:cursor-default',
                interactive && !disabled && 'hover:bg-muted',
                interactive && disabled && 'opacity-60',
                selected && cn('border-transparent ring-2', TONES[s.tone].ring),
              )}
            >
              <IconTile icon={s.icon} tone={s.tone} size="sm" solid={selected} />
              <span className="min-w-0 flex-1">
                <span className="block leading-tight font-medium">{s.label}</span>
                <span className="block truncate text-xs text-muted-foreground">{s.hint}</span>
              </span>
              {selected && <Check className={cn('size-4', TONES[s.tone].text)} aria-hidden="true" />}
            </button>
          );
        })}
      </div>

      {interactive && !ai.data?.allowed && ai.data && (
        <p className="mt-2 text-xs text-muted-foreground">
          <Wand2 className="mr-1 inline size-3 text-coral-500" aria-hidden="true" />
          AI-generated footage is off.{' '}
          <Link href="/settings/preferences" className="font-medium text-primary underline-offset-4 hover:underline">
            Turn it on
          </Link>
        </p>
      )}

      {mode === 'AiGenerated' && <AiFootageNote interactive={interactive} usage={ai.data} />}

      {mode !== 'StockOnly' && mode !== 'AiGenerated' && (
        <div className="mt-3 space-y-2 text-xs">
          {interactive ? (
            <>
              <p className={cn('text-muted-foreground', tooFew && 'text-red-600 dark:text-red-400')}>
                {readyCount === undefined
                  ? 'Checking your library…'
                  : pinned.length
                    ? `${pinned.length} picked from your library.`
                    : readyCount === 0
                      ? (folderId ? 'Nothing ready in this folder.' : 'Your library is empty.')
                      : `AI matches each stop of the trip with your ${readyCount} ready ${readyCount === 1 ? 'item' : 'items'}${folderName ? ` in “${folderName}”` : ''}.`}
                {tooFew && ` “My media” needs at least ${MIN_USER_ONLY}.`}
              </p>
              <div className="flex flex-wrap gap-2">
                {!!readyCount && (
                  <Button type="button" variant="soft" size="sm" onClick={() => setPicking(true)}>
                    <ListChecks className="size-3.5" /> {pinned.length ? 'Change picks' : 'Choose specific media'}
                  </Button>
                )}
                <Link href="/media" className={buttonVariants({ variant: 'ghost', size: 'sm' })}>
                  <Upload className="size-3.5" /> Upload
                </Link>
              </div>
              {!!folders.data?.length && (
                <label className="flex items-center gap-2">
                  <span className="shrink-0 text-muted-foreground">Folder</span>
                  <NativeSelect
                    aria-label="Use media from folder"
                    className="h-8 text-xs"
                    value={folderId ?? ''}
                    disabled={pinned.length > 0}
                    title={pinned.length > 0 ? 'Your picked items are used instead.' : undefined}
                    onChange={(e) => onFolderChange?.(e.target.value || null)}
                  >
                    <option value="">Whole library</option>
                    {folders.data.map((f) => (
                      <option key={f.id} value={f.id}>
                        {f.name} ({f.itemCount})
                      </option>
                    ))}
                  </NativeSelect>
                </label>
              )}
              <MediaPickerDialog open={picking} selected={pinned} onClose={() => setPicking(false)} onConfirm={(ids) => onPinnedChange?.(ids)} />
            </>
          ) : (
            <p className="text-muted-foreground">
              {pinned.length ? `${pinned.length} picked library items.` : folderName ? `Best matches from the “${folderName}” folder.` : 'Best matches from your media library.'}
            </p>
          )}
        </div>
      )}
    </Pane>
  );
}

/** What an AI-footage generation costs and how much of the month's allowance is left. */
function AiFootageNote({ interactive, usage }: { interactive: boolean; usage: AiVideoUsage | undefined }) {
  if (!interactive) {
    return <p className="mt-3 text-xs text-muted-foreground">AI clips open each video; reruns reuse this campaign’s clips at no extra cost.</p>;
  }
  if (!usage) return <p className="mt-3 text-xs text-muted-foreground">Checking your AI allowance…</p>;
  if (usage.clipsPerRound === 0) {
    return (
      <p className="mt-3 rounded-lg bg-red-50 p-2 text-xs text-red-800 dark:bg-red-400/10 dark:text-red-300">
        This month’s AI clips are used up ({usage.clipsUsed} of {usage.monthlyLimit}). Pick another option or{' '}
        <Link href="/settings/preferences" className="font-medium underline underline-offset-2">raise the limit</Link>.
      </p>
    );
  }
  return (
    <div className="mt-3 space-y-1 rounded-lg bg-coral-50 p-2.5 text-xs text-coral-900 dark:bg-coral-400/10 dark:text-coral-200">
      <p className="flex items-center gap-1 font-medium">
        <CircleDollarSign className="size-3.5" aria-hidden="true" /> About {usd.format(usage.estimatedCostPerRoundUsd)} for this generation
      </p>
      <p className="opacity-90">
        Up to {usage.clipsPerRound} AI clips of {usage.clipSeconds} seconds; stock fills the other scenes. Clips go to your media
        library, and revisions reuse them for free. {usage.remaining} of {usage.monthlyLimit} left this month.
      </p>
    </div>
  );
}

export const ALL_FORMATS: PostFormat[] = ['Reel', 'ImagePost', 'Carousel', 'Story'];

export const FORMAT_HINTS: Record<PostFormat, string> = {
  Reel: '9:16 video with music',
  ImagePost: '4:5 photo with highlights',
  Carousel: '4-5 swipeable slides',
  Story: '9:16 image, no caption',
};

/** Format tabs over the studio preview: one per format the campaign produced. */
export function FormatTabs({
  formats,
  active,
  onChange,
  counts,
}: {
  formats: PostFormat[];
  active: PostFormat;
  onChange: (format: PostFormat) => void;
  counts?: Partial<Record<PostFormat, number>>;
}) {
  return (
    <div role="tablist" aria-label="Format" className="flex flex-wrap gap-2">
      {formats.map((format) => {
        const { tone, icon: Icon } = FORMAT_STYLE[format];
        const selected = format === active;
        return (
          <button
            key={format}
            type="button"
            role="tab"
            aria-selected={selected}
            onClick={() => onChange(format)}
            className={cn('inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-sm font-medium transition-colors', selected ? TONES[tone].solid : TONES[tone].soft)}
          >
            <Icon className="size-3.5" aria-hidden="true" />
            {FORMAT_LABELS[format]}
            {counts?.[format] !== undefined && <span className="rounded-full bg-black/10 px-1.5 text-[11px] tabular-nums">{counts[format]}</span>}
          </button>
        );
      })}
    </div>
  );
}

/** Multi-select of the formats a new campaign should produce (at least one). */
export function FormatPicker({ value, onChange }: { value: PostFormat[]; onChange: (formats: PostFormat[]) => void }) {
  const toggle = (format: PostFormat) => {
    const next = value.includes(format) ? value.filter((f) => f !== format) : [...value, format];
    if (next.length) onChange(ALL_FORMATS.filter((f) => next.includes(f)));
  };
  return (
    <div className="grid grid-cols-2 gap-2" role="group" aria-label="Formats to create">
      {ALL_FORMATS.map((format) => {
        const { tone, icon: Icon } = FORMAT_STYLE[format];
        const selected = value.includes(format);
        return (
          <button
            key={format}
            type="button"
            aria-pressed={selected}
            onClick={() => toggle(format)}
            className={cn(
              'flex flex-col items-start gap-1 rounded-xl border p-2.5 text-left transition-colors',
              selected ? cn('border-transparent ring-2', TONES[tone].ring, TONES[tone].soft) : 'hover:bg-muted',
            )}
          >
            <span className="flex w-full items-center gap-1.5 text-sm font-semibold">
              <Icon className={cn('size-4', !selected && TONES[tone].text)} aria-hidden="true" />
              {FORMAT_LABELS[format]}
              {selected && <Check className="ml-auto size-3.5" aria-hidden="true" />}
            </span>
            <span className={cn('text-[11px] leading-tight', selected ? 'opacity-80' : 'text-muted-foreground')}>{FORMAT_HINTS[format]}</span>
          </button>
        );
      })}
    </div>
  );
}
