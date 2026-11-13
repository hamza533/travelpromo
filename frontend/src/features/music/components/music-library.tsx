'use client';

import { Music, Pause, Play, Trash2, Upload } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { toast } from 'sonner';
import { EmptyState } from '@/components/empty-state';
import { NativeSelect } from '@/components/native-select';
import { formatBytes } from '@/components/storage-meter';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage, isStorageFull } from '@/lib/api-client';
import { usePermissions } from '@/features/team/api';
import { useDeleteMusic, useMusic, useUpdateMusic, useUploadMusic } from '../api';
import { ACCEPTED_MUSIC, MAX_MUSIC_BYTES, MUSIC_MOODS, type MusicMood, type MusicTrack } from '../types';

/** One shared player, so starting a track stops the previous one. */
export function useTrackPlayer() {
  const audio = useRef<HTMLAudioElement | null>(null);
  const [playing, setPlaying] = useState<string | null>(null);
  useEffect(() => () => audio.current?.pause(), []);
  const toggle = (track: MusicTrack) => {
    if (playing === track.id) {
      audio.current?.pause();
      setPlaying(null);
      return;
    }
    audio.current?.pause();
    const player = new Audio(track.url);
    player.onended = () => setPlaying(null);
    audio.current = player;
    void player.play().then(() => setPlaying(track.id), () => setPlaying(null));
  };
  return { playing, toggle };
}

/** The agency's own soundtracks for Reels (Media → Music). */
export function MusicLibrary() {
  const music = useMusic();
  const upload = useUploadMusic();
  const { canEdit } = usePermissions();
  const inputRef = useRef<HTMLInputElement>(null);
  const [progress, setProgress] = useState<number | null>(null);
  const player = useTrackPlayer();

  const onFiles = async (files: FileList) => {
    for (const file of [...files]) {
      if (file.size > MAX_MUSIC_BYTES) {
        toast.error(`${file.name}: music files can be up to ${formatBytes(MAX_MUSIC_BYTES)}.`);
        continue;
      }
      setProgress(0);
      try {
        await upload.mutateAsync({ file, onProgress: setProgress });
        toast.success(`${file.name} added.`);
      } catch (e) {
        toast.error(isStorageFull(e) ? 'Storage is full.' : errorMessage(e));
      }
    }
    setProgress(null);
  };

  return (
    <section aria-label="Music" className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border bg-card p-4">
        <div className="space-y-1 text-sm">
          <p className="font-medium">Your music for Reels</p>
          <p className="text-muted-foreground">
            MP3 or M4A, up to 15 MB. Give each track a mood: with automatic music, every video idea gets a track that matches its mood. Only use music
            you have the rights to.
          </p>
        </div>
        {canEdit && (
          <Button className="bg-sky-600 text-white hover:bg-sky-700" disabled={progress !== null} onClick={() => inputRef.current?.click()}>
            <Upload className="size-4" /> {progress !== null ? `Uploading ${Math.round(progress * 100)}%` : 'Upload music'}
          </Button>
        )}
        <input
          ref={inputRef}
          type="file"
          accept={ACCEPTED_MUSIC}
          multiple
          hidden
          onChange={(e) => {
            if (e.target.files?.length) void onFiles(e.target.files);
            e.target.value = '';
          }}
        />
      </div>

      {music.isPending && <Skeleton className="h-32 rounded-2xl" />}
      {music.isError && (
        <Alert variant="destructive">
          <AlertDescription>{errorMessage(music.error)}</AlertDescription>
        </Alert>
      )}
      {music.data?.length === 0 && (
        <EmptyState
          icon={Music}
          tone="sky"
          title="No music of your own yet"
          description="Your Reels use our built-in tracks until you add some. Upload tracks to give your videos your own sound."
        />
      )}
      {!!music.data?.length && (
        <ul className="divide-y rounded-2xl border bg-card">
          {music.data.map((track) => (
            <TrackRow key={`${track.id}:${track.title}`} track={track} editable={canEdit} playing={player.playing === track.id} onToggle={() => player.toggle(track)} />
          ))}
        </ul>
      )}
    </section>
  );
}

function TrackRow({ track, editable, playing, onToggle }: { track: MusicTrack; editable: boolean; playing: boolean; onToggle: () => void }) {
  const update = useUpdateMusic();
  const remove = useDeleteMusic();
  // The row is keyed by the saved title, so a rename elsewhere resets this draft.
  const [title, setTitle] = useState(track.title);

  const save = (next: { title?: string; mood?: MusicMood }) => {
    const change = { id: track.id, title: (next.title ?? title).trim() || track.title, mood: next.mood ?? track.mood };
    if (change.title === track.title && change.mood === track.mood) return;
    update.mutate(change, { onError: (e) => (toast.error(errorMessage(e)), setTitle(track.title)) });
  };

  return (
    <li className="flex flex-wrap items-center gap-3 p-3">
      <Button variant="soft" size="icon" aria-label={playing ? `Pause ${track.title}` : `Play ${track.title}`} onClick={onToggle}>
        {playing ? <Pause className="size-4" /> : <Play className="size-4" />}
      </Button>
      {editable ? (
        <Input
          value={title}
          aria-label="Track name"
          maxLength={120}
          className="min-w-40 flex-1"
          onChange={(e) => setTitle(e.target.value)}
          onBlur={() => save({ title })}
          onKeyDown={(e) => e.key === 'Enter' && e.currentTarget.blur()}
        />
      ) : (
        <span className="min-w-40 flex-1 truncate font-medium">{track.title}</span>
      )}
      <NativeSelect
        aria-label="Mood"
        className="w-36"
        value={track.mood}
        disabled={!editable}
        onChange={(e) => save({ mood: e.target.value as MusicMood })}
      >
        {MUSIC_MOODS.map((m) => (
          <option key={m} value={m}>
            {m}
          </option>
        ))}
      </NativeSelect>
      <span className="w-16 text-right text-xs text-muted-foreground tabular-nums">{formatBytes(track.sizeBytes)}</span>
      {editable && (
        <Button
          variant="ghost"
          size="icon"
          aria-label={`Delete ${track.title}`}
          disabled={remove.isPending}
          onClick={() => {
            if (!window.confirm(`Delete “${track.title}”? Campaigns that chose it will pick music automatically.`)) return;
            remove.mutate(track.id, { onError: (e) => toast.error(errorMessage(e)) });
          }}
        >
          <Trash2 className="size-4" />
        </Button>
      )}
    </li>
  );
}
