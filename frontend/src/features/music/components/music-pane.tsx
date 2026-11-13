'use client';

import { Check, Music, Pause, Play, Sparkles, Upload, VolumeX, type LucideIcon } from 'lucide-react';
import Link from 'next/link';
import { Button, buttonVariants } from '@/components/ui/button';
import { IconTile } from '@/components/ui/icon-tile';
import { TONES, type Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { Pane } from '@/features/studio/components/studio-panes';
import { useMusic } from '../api';
import type { MusicMode } from '../types';
import { useTrackPlayer } from './music-library';

const MODES: { mode: MusicMode; label: string; hint: string; icon: LucideIcon; tone: Tone }[] = [
  { mode: 'Auto', label: 'Automatic', hint: 'A track that fits each idea’s mood', icon: Sparkles, tone: 'violet' },
  { mode: 'Track', label: 'Choose a track', hint: 'One of your own tracks for all videos', icon: Music, tone: 'sky' },
  { mode: 'None', label: 'No music', hint: 'Silent videos', icon: VolumeX, tone: 'slate' },
];

type MusicPaneProps = {
  mode: MusicMode;
  trackId: string | null;
  /** Omit to render read-only (the studio shows what a campaign used). */
  onChange?: (mode: MusicMode, trackId: string | null) => void;
};

/** Soundtrack for the campaign's Reels. */
export function MusicPane({ mode, trackId, onChange }: MusicPaneProps) {
  const interactive = !!onChange;
  const music = useMusic();
  const tracks = music.data ?? [];
  const player = useTrackPlayer();
  const chosen = tracks.find((t) => t.id === trackId);

  return (
    <Pane title="Music" icon={Music} tone="violet">
      <div className="space-y-2" role="radiogroup" aria-label="Music">
        {MODES.filter((m) => interactive || m.mode === mode).map((m) => {
          const selected = m.mode === mode;
          const disabled = !interactive || (m.mode === 'Track' && tracks.length === 0);
          return (
            <button
              key={m.mode}
              type="button"
              role="radio"
              aria-checked={selected}
              disabled={disabled}
              onClick={() => onChange?.(m.mode, m.mode === 'Track' ? (trackId ?? tracks[0]?.id ?? null) : null)}
              className={cn(
                'flex w-full items-center gap-2.5 rounded-xl border p-2 text-left text-sm transition-colors disabled:cursor-default',
                interactive && !disabled && 'hover:bg-muted',
                interactive && disabled && 'opacity-60',
                selected && cn('border-transparent ring-2', TONES[m.tone].ring),
              )}
            >
              <IconTile icon={m.icon} tone={m.tone} size="sm" solid={selected} />
              <span className="min-w-0 flex-1">
                <span className="block leading-tight font-medium">{m.label}</span>
                <span className="block truncate text-xs text-muted-foreground">
                  {m.mode === 'Track' && !interactive && chosen ? chosen.title : m.hint}
                </span>
              </span>
              {selected && <Check className={cn('size-4', TONES[m.tone].text)} aria-hidden="true" />}
            </button>
          );
        })}
      </div>

      {interactive && mode === 'Track' && tracks.length > 0 && (
        <ul className="mt-3 max-h-48 space-y-1 overflow-y-auto" aria-label="Your tracks">
          {tracks.map((t) => (
            <li key={t.id} className={cn('flex items-center gap-2 rounded-lg p-1 text-sm', t.id === trackId && 'bg-muted')}>
              <Button type="button" variant="ghost" size="icon-sm" aria-label={player.playing === t.id ? `Pause ${t.title}` : `Play ${t.title}`} onClick={() => player.toggle(t)}>
                {player.playing === t.id ? <Pause className="size-3.5" /> : <Play className="size-3.5" />}
              </Button>
              <label className="flex min-w-0 flex-1 cursor-pointer items-center gap-2">
                <input type="radio" name="music-track" className="accent-primary" checked={t.id === trackId} onChange={() => onChange?.('Track', t.id)} />
                <span className="truncate">{t.title}</span>
                <span className="ml-auto text-xs text-muted-foreground">{t.mood}</span>
              </label>
            </li>
          ))}
        </ul>
      )}

      {interactive && (
        <p className="mt-3 text-xs text-muted-foreground">
          {tracks.length === 0 ? 'Automatic uses our built-in tracks. ' : `Automatic uses your ${tracks.length} track${tracks.length === 1 ? '' : 's'} first. `}
          <Link href="/media?tab=music" className={cn(buttonVariants({ variant: 'link', size: 'sm' }), 'h-auto px-0 text-xs')}>
            <Upload className="size-3" /> Add music
          </Link>
        </p>
      )}
    </Pane>
  );
}
