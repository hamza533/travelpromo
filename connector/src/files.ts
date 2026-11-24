// Local files the assistant may read: only inside the folders listed in TRAVELPROMO_FOLDERS.
// Every path is resolved to its real location (symbolic links and ".." followed) before the check,
// so a link inside a shared folder can't point the assistant somewhere else.
import { realpath, readdir, stat } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';

export class UserError extends Error {}

export type MediaKind = 'photo' | 'video' | 'audio';

const KINDS: Record<string, MediaKind> = {
  '.jpg': 'photo', '.jpeg': 'photo', '.png': 'photo', '.webp': 'photo',
  '.mp4': 'video', '.mov': 'video', '.webm': 'video', '.m4v': 'video',
  '.mp3': 'audio', '.m4a': 'audio',
};

/** Upload limits, the same as the app's. */
export const MAX_BYTES: Record<MediaKind, number> = {
  photo: 20 * 1024 * 1024,
  video: 500 * 1024 * 1024,
  audio: 15 * 1024 * 1024,
};

export const kindOf = (file: string): MediaKind | null => KINDS[path.extname(file).toLowerCase()] ?? null;

const caseInsensitive = process.platform === 'win32' || process.platform === 'darwin';
const norm = (p: string) => (caseInsensitive ? p.toLowerCase() : p);

/** True when `real` is `root` itself or below it (both already real, absolute paths). */
export function isInside(real: string, root: string): boolean {
  const r = norm(path.resolve(root));
  const p = norm(path.resolve(real));
  if (p === r) return true;
  return p.startsWith(r.endsWith(path.sep) ? r : r + path.sep);
}

/** "~" → home; several folders separated by ";" or new lines (or the system's path separator). */
export function parseFolders(value: string | undefined): string[] {
  if (!value?.trim()) return [];
  const separators = new RegExp(`[;\\n${path.delimiter === ':' ? ':' : ''}]`);
  return value
    .split(separators)
    .map((f) => f.trim().replace(/^["']|["']$/g, ''))
    .filter(Boolean)
    .map((f) => (f === '~' || f.startsWith('~/') || f.startsWith('~\\') ? path.join(os.homedir(), f.slice(1)) : f))
    .map((f) => path.resolve(f));
}

export class LocalFolders {
  private constructor(
    /** Real paths of the shared folders that exist. */
    readonly roots: string[],
    /** Listed folders that don't exist (reported, not fatal). */
    readonly missing: string[],
  ) {}

  static async open(folders: string[]): Promise<LocalFolders> {
    const roots: string[] = [];
    const missing: string[] = [];
    for (const folder of folders) {
      try {
        const real = await realpath(folder);
        if ((await stat(real)).isDirectory()) roots.push(real);
        else missing.push(folder);
      } catch {
        missing.push(folder);
      }
    }
    return new LocalFolders(roots, missing);
  }

  private ensureShared() {
    if (this.roots.length === 0) {
      throw new UserError(
        'No folders on this computer are shared with TravelPromo. Add them to TRAVELPROMO_FOLDERS in the assistant\'s TravelPromo settings (see Settings → Connected tools), then restart the assistant.',
      );
    }
  }

  /**
   * The real path of a file or folder the assistant asked for, if it's inside a shared folder.
   * Relative paths are tried against each shared folder in turn.
   */
  async resolve(input: string): Promise<string> {
    this.ensureShared();
    const raw = input.trim().replace(/^["']|["']$/g, '');
    if (!raw) return this.roots[0];
    const expanded = raw === '~' || raw.startsWith('~/') || raw.startsWith('~\\') ? path.join(os.homedir(), raw.slice(1)) : raw;
    const candidates = path.isAbsolute(expanded) ? [expanded] : this.roots.map((root) => path.join(root, expanded));

    let found: string | null = null;
    for (const candidate of candidates) {
      try {
        found = await realpath(candidate);
        break;
      } catch {
        // try the next shared folder
      }
    }
    if (!found) throw new UserError(`Couldn't find "${input}" in the shared folders.`);
    if (!this.roots.some((root) => isInside(found!, root))) {
      throw new UserError(`"${input}" is outside the folders shared with TravelPromo (${this.roots.join(', ')}).`);
    }
    return found;
  }

  /** Photos, videos and music in a shared folder (optionally its subfolders too), newest first. */
  async list(folder: string, options: { recursive?: boolean; limit?: number; kinds?: MediaKind[] } = {}) {
    const dir = await this.resolve(folder);
    if (!(await stat(dir)).isDirectory()) throw new UserError(`"${folder}" is a file, not a folder.`);
    const limit = Math.min(Math.max(options.limit ?? 200, 1), 1000);
    const files: { path: string; kind: MediaKind; bytes: number; modified: string }[] = [];
    const folders: string[] = [];
    let skipped = 0;

    const walk = async (current: string, depth: number) => {
      let entries;
      try {
        entries = await readdir(current, { withFileTypes: true });
      } catch {
        return; // unreadable folder: skip it
      }
      for (const entry of entries) {
        if (entry.name.startsWith('.')) continue;
        const full = path.join(current, entry.name);
        if (entry.isDirectory()) {
          if (depth === 0) folders.push(full);
          if (options.recursive && depth < 6) await walk(full, depth + 1);
          continue;
        }
        // Symbolic links are only followed when they stay inside a shared folder.
        let real = full;
        if (entry.isSymbolicLink()) {
          try {
            real = await realpath(full);
          } catch {
            continue;
          }
          if (!this.roots.some((root) => isInside(real, root))) continue;
        }
        const kind = kindOf(entry.name);
        if (!kind || (options.kinds && !options.kinds.includes(kind))) continue;
        if (files.length >= limit) {
          skipped++;
          continue;
        }
        try {
          const s = await stat(real);
          if (s.isFile()) files.push({ path: full, kind, bytes: s.size, modified: s.mtime.toISOString() });
        } catch {
          // vanished or unreadable
        }
      }
    };
    await walk(dir, 0);
    files.sort((a, b) => b.modified.localeCompare(a.modified));
    return { folder: dir, files, subfolders: folders, skipped };
  }
}
