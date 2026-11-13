import { createHash } from 'node:crypto';
import { readdir } from 'node:fs/promises';
import path from 'node:path';
import { config } from './config.js';

const AUDIO_EXTENSIONS = new Set(['.mp3', '.m4a', '.wav', '.ogg']);

async function tracksIn(folder: string): Promise<string[]> {
  const entries = await readdir(path.join(config.audioDir, folder), { withFileTypes: true }).catch(() => []);
  return entries
    .filter((e) => e.isFile() && AUDIO_EXTENSIONS.has(path.extname(e.name).toLowerCase()))
    .map((e) => path.posix.join(folder, e.name))
    .sort();
}

/** Built-in tracks across all mood folders (shown by /health). */
export async function countTracks(): Promise<number> {
  const folders = await readdir(config.audioDir, { withFileTypes: true }).catch(() => []);
  return (await Promise.all(folders.filter((f) => f.isDirectory()).map((f) => tracksIn(f.name)))).flat().length;
}

/**
 * Picks a track for the mood from audio/<mood>/ (falling back to any mood folder).
 * The pick is stable per seed, so a campaign's three variants and their re-renders share
 * one soundtrack. Returns a path relative to the audio dir, or null if there's no music.
 */
export async function pickTrack(mood: string | undefined, seed: string): Promise<string | null> {
  let tracks = mood ? await tracksIn(mood.toLowerCase()) : [];
  if (tracks.length === 0) {
    const folders = await readdir(config.audioDir, { withFileTypes: true }).catch(() => []);
    tracks = (await Promise.all(folders.filter((f) => f.isDirectory()).map((f) => tracksIn(f.name)))).flat();
  }
  if (tracks.length === 0) return null;

  const index = createHash('sha1').update(seed).digest().readUInt32BE(0) % tracks.length;
  return tracks[index];
}
