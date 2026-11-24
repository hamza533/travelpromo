// Pictures the assistant can look at: local photos (shrunk), frames from local videos (with ffmpeg,
// if installed) and previews of TravelPromo media and drafts.
import { execFile } from 'node:child_process';
import { readFile, stat } from 'node:fs/promises';
import path from 'node:path';
import { promisify } from 'node:util';
import { UserError } from './files.js';

const run = promisify(execFile);

export type Picture = { data: string; mimeType: string; width?: number; height?: number };

/** Assistants accept images up to ~5 MB; stay well under it. */
const MAX_RAW_BYTES = 3.5 * 1024 * 1024;

type Sharp = typeof import('sharp');
let sharpModule: Sharp | null | undefined;
async function loadSharp(): Promise<Sharp | null> {
  if (sharpModule === undefined) {
    try {
      sharpModule = ((await import('sharp')) as unknown as { default: Sharp }).default;
    } catch {
      sharpModule = null; // optional: no prebuilt binary for this computer
    }
  }
  return sharpModule;
}

const MIME: Record<string, string> = { '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.png': 'image/png', '.webp': 'image/webp' };

/** Shrinks to fit `maxSize` on its longest side, as JPEG. Without sharp, small files pass as they are. */
export async function shrink(input: Buffer, maxSize: number, mimeHint = 'image/jpeg'): Promise<Picture> {
  const sharp = await loadSharp();
  if (sharp) {
    const { data, info } = await sharp(input, { failOn: 'none' })
      .rotate() // respect the camera's orientation
      .resize({ width: maxSize, height: maxSize, fit: 'inside', withoutEnlargement: true })
      .jpeg({ quality: 80 })
      .toBuffer({ resolveWithObject: true });
    return { data: data.toString('base64'), mimeType: 'image/jpeg', width: info.width, height: info.height };
  }
  if (input.length <= MAX_RAW_BYTES) return { data: input.toString('base64'), mimeType: mimeHint };
  throw new UserError('This picture is too large to show here. Reinstall the connector so it can shrink pictures, or upload it and use view_media.');
}

export async function photoDetails(file: string): Promise<{ width?: number; height?: number }> {
  const sharp = await loadSharp();
  if (!sharp) return {};
  try {
    const meta = await sharp(file).metadata();
    const turned = (meta.orientation ?? 1) >= 5;
    return turned ? { width: meta.height, height: meta.width } : { width: meta.width, height: meta.height };
  } catch {
    return {};
  }
}

export async function localPhoto(file: string, maxSize: number): Promise<Picture> {
  const s = await stat(file);
  if (s.size > 60 * 1024 * 1024) throw new UserError('That file is too large to be a photo.');
  return shrink(await readFile(file), maxSize, MIME[path.extname(file).toLowerCase()] ?? 'image/jpeg');
}

// ── Video frames (ffmpeg) ─────────────────────────────────────────────────────

const ffmpeg = () => process.env.TRAVELPROMO_FFMPEG || 'ffmpeg';

let ffmpegAvailable: boolean | undefined;
export async function hasFfmpeg(): Promise<boolean> {
  if (ffmpegAvailable === undefined) {
    try {
      await run(ffmpeg(), ['-version'], { timeout: 10_000 });
      ffmpegAvailable = true;
    } catch {
      ffmpegAvailable = false;
    }
  }
  return ffmpegAvailable;
}

/** Length and frame size from ffmpeg's own report ("Duration: 00:00:12.34", "1080x1920"). */
export async function videoDetails(file: string): Promise<{ seconds?: number; width?: number; height?: number }> {
  if (!(await hasFfmpeg())) return {};
  let report = '';
  try {
    await run(ffmpeg(), ['-hide_banner', '-i', file], { timeout: 20_000 });
  } catch (error) {
    report = String((error as { stderr?: string }).stderr ?? ''); // ffmpeg exits 1 without an output file
  }
  const d = /Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)/.exec(report);
  const size = /Video:.*?(\d{2,5})x(\d{2,5})/.exec(report);
  const rotated = /rotate\s*:\s*-?(90|270)|displaymatrix: rotation of -?(90|270)/.test(report);
  const w = size ? Number(size[1]) : undefined;
  const h = size ? Number(size[2]) : undefined;
  return {
    seconds: d ? Number(d[1]) * 3600 + Number(d[2]) * 60 + Number(d[3]) : undefined,
    width: rotated ? h : w,
    height: rotated ? w : h,
  };
}

/** `count` frames spread over the video, each shrunk to fit `maxSize`. */
export async function videoFrames(file: string, count: number, maxSize: number): Promise<{ frames: (Picture & { at: number })[]; seconds?: number }> {
  if (!(await hasFfmpeg())) {
    throw new UserError('Showing video frames needs ffmpeg on this computer (free, ffmpeg.org). Without it, upload the video and use view_media.');
  }
  const { seconds } = await videoDetails(file);
  const length = seconds && seconds > 0 ? seconds : 10;
  const frames: (Picture & { at: number })[] = [];
  for (let i = 0; i < count; i++) {
    const at = Math.min(length * ((i + 0.5) / count), Math.max(length - 0.1, 0));
    const { stdout } = await run(
      ffmpeg(),
      ['-hide_banner', '-loglevel', 'error', '-ss', at.toFixed(2), '-i', file, '-frames:v', '1',
        '-vf', `scale='min(${maxSize},iw)':'min(${maxSize},ih)':force_original_aspect_ratio=decrease`, '-f', 'image2pipe', '-vcodec', 'mjpeg', '-'],
      { encoding: 'buffer', timeout: 60_000, maxBuffer: 20 * 1024 * 1024 },
    );
    if (stdout.length > 0) frames.push({ ...(await shrink(stdout, maxSize)), at: Math.round(at * 10) / 10 });
  }
  return { frames, seconds };
}

/** A picture from TravelPromo's media address (library items, draft previews). */
export async function remotePicture(url: string, maxSize: number): Promise<Picture> {
  const response = await fetch(url, { signal: AbortSignal.timeout(60_000) });
  if (!response.ok) throw new UserError(`Couldn't load the preview (${response.status}).`);
  const type = response.headers.get('content-type') ?? 'image/jpeg';
  if (!type.startsWith('image/')) throw new UserError('That item has no picture preview.');
  return shrink(Buffer.from(await response.arrayBuffer()), maxSize, type);
}
