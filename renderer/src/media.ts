import { spawn } from 'node:child_process';
import { mkdir, stat } from 'node:fs/promises';
import path from 'node:path';
import { config } from './config.js';

// Media-library processing: makes uploads safe and cheap to render, and samples frames for the
// AI tagger. Videos are re-encoded to H.264 ≤1920 px on the long side, ≤60 s, no audio (promos
// carry their own music); photos are kept as uploaded.

export type MediaJob = { agencyId: string; assetId: string; relativePath: string; type: 'Photo' | 'Video' };

export type ProcessedFile = {
  relativePath: string;
  contentType: 'video/mp4' | 'image/jpeg';
  role: 'Video' | 'Poster';
  width: number;
  height: number;
};

export type MediaResult = {
  width: number;
  height: number;
  durationSeconds: number | null;
  files: ProcessedFile[];
  /** Small JPEG frames (base64) for vision tagging. */
  frames: string[];
};

const MAX_LONG_SIDE = 1920;
const MAX_SECONDS = 60;

function run(command: string, args: string[]): Promise<Buffer> {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, { stdio: ['ignore', 'pipe', 'pipe'] });
    const out: Buffer[] = [];
    let err = '';
    child.stdout.on('data', (chunk: Buffer) => out.push(chunk));
    child.stderr.on('data', (chunk: Buffer) => {
      err = (err + chunk.toString()).slice(-2000);
    });
    child.on('error', reject);
    child.on('close', (code) =>
      code === 0 ? resolve(Buffer.concat(out)) : reject(new Error(`${command} exited with ${code}: ${err.trim().split('\n').slice(-3).join(' | ')}`)),
    );
  });
}

type Probe = { width: number; height: number; durationSeconds: number | null };

async function probe(file: string): Promise<Probe> {
  const json = JSON.parse((await run('ffprobe', ['-v', 'error', '-print_format', 'json', '-show_streams', '-show_format', file])).toString());
  const video = (json.streams ?? []).find((s: { codec_type?: string }) => s.codec_type === 'video');
  if (!video?.width || !video?.height) throw new Error('No picture found in the file.');

  // Phones store portrait video as landscape + a rotation flag.
  const rotation = Math.abs(
    Number(video.side_data_list?.find((d: { rotation?: number }) => d.rotation !== undefined)?.rotation ?? video.tags?.rotate ?? 0),
  );
  const quarterTurn = rotation % 180 === 90;
  const duration = Number(json.format?.duration ?? video.duration);
  return {
    width: quarterTurn ? video.height : video.width,
    height: quarterTurn ? video.width : video.height,
    durationSeconds: Number.isFinite(duration) && duration > 0 ? duration : null,
  };
}

/**
 * One baseline JPEG frame at `seconds`, scaled to `width`, as a Buffer (piped, nothing on disk).
 * Stills get no seek at all: `-ss 0` on an image input makes ffmpeg encode nothing. Full-range
 * yuvj420p keeps the JPEG standard-conformant (Gemini rejects ffmpeg's limited-range default).
 */
async function frameAt(file: string, seconds: number | null, width: number): Promise<Buffer> {
  const seek = seconds === null ? [] : ['-ss', seconds.toFixed(2)];
  const jpeg = await run('ffmpeg', [
    '-v', 'error', ...seek, '-i', file, '-frames:v', '1', '-vf', `scale='min(${width},iw)':-2,format=yuvj420p`,
    '-f', 'image2pipe', '-c:v', 'mjpeg', '-q:v', '5', 'pipe:1',
  ]);
  if (jpeg.length < 3 || jpeg[0] !== 0xff || jpeg[1] !== 0xd8) throw new Error('Could not extract a frame.');
  return jpeg;
}

// One at a time: transcoding is CPU-bound, like rendering.
let queue: Promise<unknown> = Promise.resolve();
const enqueue = <T>(task: () => Promise<T>): Promise<T> => {
  const run = queue.then(task, task);
  queue = run.catch(() => undefined);
  return run;
};

export function processMedia(job: MediaJob): Promise<MediaResult> {
  return enqueue(async () => {
    const started = Date.now();
    const input = path.join(config.mediaRoot, job.relativePath);
    await stat(input); // clear "not found" before ffmpeg's cryptic one

    if (job.type === 'Photo') {
      const info = await probe(input);
      const frame = await frameAt(input, null, 768);
      return { width: info.width, height: info.height, durationSeconds: null, files: [], frames: [frame.toString('base64')] };
    }

    const agencyDir = job.agencyId.replaceAll('-', '').toLowerCase();
    const assetName = job.assetId.replaceAll('-', '').toLowerCase();
    const relativeDir = path.posix.join('renders', agencyDir, 'media');
    await mkdir(path.join(config.mediaRoot, relativeDir), { recursive: true });
    const videoRel = path.posix.join(relativeDir, `${assetName}.mp4`);
    const posterRel = path.posix.join(relativeDir, `${assetName}-poster.jpg`);
    const videoOut = path.join(config.mediaRoot, videoRel);
    const posterOut = path.join(config.mediaRoot, posterRel);

    // Scale so the long side is ≤1920 (never upscale), keeping even dimensions for H.264.
    const scale = `scale=w='trunc(min(1,${MAX_LONG_SIDE}/max(iw,ih))*iw/2)*2':h='trunc(min(1,${MAX_LONG_SIDE}/max(iw,ih))*ih/2)*2'`;
    await run('ffmpeg', [
      '-v', 'error', '-y', '-i', input, '-t', String(MAX_SECONDS), '-an', '-vf', `${scale},fps=30`,
      '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '23', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', videoOut,
    ]);

    const info = await probe(videoOut);
    const duration = info.durationSeconds ?? 1;
    await run('ffmpeg', ['-v', 'error', '-y', '-ss', Math.min(1, duration / 2).toFixed(2), '-i', videoOut, '-frames:v', '1', '-vf', "scale='min(720,iw)':-2", '-q:v', '4', posterOut]);
    // Frames are a nice-to-have for AI tags; a clip too short for one sample point must not fail the upload.
    const frames = (await Promise.all([0.15, 0.5, 0.85].map((t) => frameAt(videoOut, duration * t, 512).catch(() => null)))).filter(
      (f): f is Buffer => f !== null,
    );

    console.log(`[media] ${job.assetId} video ${info.width}x${info.height} ${duration.toFixed(1)}s in ${((Date.now() - started) / 1000).toFixed(1)}s`);
    return {
      width: info.width,
      height: info.height,
      durationSeconds: info.durationSeconds,
      files: [
        { relativePath: videoRel, contentType: 'video/mp4', role: 'Video', width: info.width, height: info.height },
        {
          relativePath: posterRel,
          contentType: 'image/jpeg',
          role: 'Poster',
          width: Math.min(720, info.width),
          height: Math.round((info.height * Math.min(720, info.width)) / info.width),
        },
      ],
      frames: frames.map((f) => f.toString('base64')),
    };
  });
}

export type StoredClip = {
  relativePath: string;
  posterRelativePath: string;
  width: number;
  height: number;
  durationSeconds: number | null;
  sizeBytes: number;
  /** Public URL (as the API serves it), usable in render props. */
  url: string;
};

const MAX_AI_CLIP_SECONDS = 15;

/**
 * An AI-generated clip (downloaded by n8n, sent here as raw MP4 bytes): normalized like an upload
 * (H.264, ≤1920 px, 30 fps, audio stripped — the model adds its own soundtrack) into the agency's
 * media folder, plus a poster. The API registers both as a media-library asset.
 */
export function storeAiClip(agencyId: string, clipId: string, input: string): Promise<StoredClip> {
  return enqueue(async () => {
    const agencyDir = agencyId.replaceAll('-', '').toLowerCase();
    const name = `ai-${clipId.replaceAll('-', '').toLowerCase()}`;
    const relativeDir = path.posix.join('renders', agencyDir, 'media');
    await mkdir(path.join(config.mediaRoot, relativeDir), { recursive: true });
    const videoRel = path.posix.join(relativeDir, `${name}.mp4`);
    const posterRel = path.posix.join(relativeDir, `${name}-poster.jpg`);
    const videoOut = path.join(config.mediaRoot, videoRel);

    const source = await probe(input); // rejects anything that isn't a video before encoding
    const scale = `scale=w='trunc(min(1,${MAX_LONG_SIDE}/max(iw,ih))*iw/2)*2':h='trunc(min(1,${MAX_LONG_SIDE}/max(iw,ih))*ih/2)*2'`;
    await run('ffmpeg', [
      '-v', 'error', '-y', '-i', input, '-t', String(MAX_AI_CLIP_SECONDS), '-an', '-vf', `${scale},fps=30`,
      '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '21', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', videoOut,
    ]);
    const info = await probe(videoOut);
    const duration = info.durationSeconds ?? source.durationSeconds ?? 1;
    await run('ffmpeg', ['-v', 'error', '-y', '-ss', Math.min(1, duration / 2).toFixed(2), '-i', videoOut, '-frames:v', '1', '-vf', "scale='min(720,iw)':-2", '-q:v', '4', path.join(config.mediaRoot, posterRel)]);

    console.log(`[ai-clip] ${clipId} ${info.width}x${info.height} ${duration.toFixed(1)}s`);
    return {
      relativePath: videoRel,
      posterRelativePath: posterRel,
      width: info.width,
      height: info.height,
      durationSeconds: info.durationSeconds,
      sizeBytes: (await stat(videoOut)).size,
      url: `${config.backendPublicUrl}/media/${videoRel}`,
    };
  });
}

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export const isUuid = (value: unknown) => UUID.test(String(value));

export function parseMediaJob(body: unknown): MediaJob {
  const job = body as Partial<MediaJob>;
  if (!job || typeof job !== 'object') throw new Error('Body must be a JSON object.');
  if (!UUID.test(String(job.agencyId))) throw new Error('agencyId must be a UUID.');
  if (!UUID.test(String(job.assetId))) throw new Error('assetId must be a UUID.');
  if (job.type !== 'Photo' && job.type !== 'Video') throw new Error('type must be Photo or Video.');
  const rel = String(job.relativePath ?? '');
  // Only the agency's own uploads, never a path that climbs out of the media root.
  const prefix = `${String(job.agencyId).replaceAll('-', '').toLowerCase()}/upload/`;
  if (!rel.startsWith(prefix) || rel.includes('..') || rel.includes('\\')) throw new Error("relativePath must be one of the agency's uploads.");
  return { agencyId: job.agencyId!, assetId: job.assetId!, relativePath: rel, type: job.type };
}

// ── Sample posts: frames for the AI to read an example's style ───────────────

export type SampleJob = { agencyId: string; sampleId: string; mediaType: 'video' | 'image'; relativePaths: string[] };

export type SampleFrames = {
  /** Small JPEG frames (base64): up to 5 from a video, one per image. */
  frames: string[];
  durationSeconds: number | null;
  /** Hard cuts found in a video (pace hint); null for images. */
  sceneCuts: number | null;
};

/** Counts hard cuts (frame-to-frame changes above a threshold) in the first 60 s. */
async function countSceneCuts(file: string): Promise<number | null> {
  try {
    // metadata=print:file=- writes one "pts_time" line per detected cut to stdout.
    const out = await run('ffmpeg', ['-v', 'error', '-t', '60', '-i', file, '-an', '-vf', "scale=320:-2,select='gt(scene,0.35)',metadata=print:file=-", '-f', 'null', '-']);
    return (out.toString().match(/pts_time/g) ?? []).length;
  } catch {
    return null;
  }
}

export function sampleFrames(job: SampleJob): Promise<SampleFrames> {
  return enqueue(async () => {
    const inputs = job.relativePaths.map((p) => path.join(config.mediaRoot, p));
    for (const input of inputs) await stat(input);

    if (job.mediaType === 'image') {
      const frames = [];
      for (const input of inputs) frames.push((await frameAt(input, null, 768)).toString('base64'));
      return { frames, durationSeconds: null, sceneCuts: null };
    }

    const input = inputs[0];
    const info = await probe(input);
    const duration = info.durationSeconds ?? 0;
    const points = duration > 0 ? [0.08, 0.3, 0.5, 0.7, 0.92].map((f) => f * duration) : [0];
    const frames = [];
    for (const at of points) frames.push((await frameAt(input, at, 640)).toString('base64'));
    return { frames, durationSeconds: info.durationSeconds, sceneCuts: await countSceneCuts(input) };
  });
}

export function parseSampleJob(body: unknown): SampleJob {
  const b = body as Partial<SampleJob>;
  const agency = String(b.agencyId ?? '').replaceAll('-', '').toLowerCase();
  if (!/^[0-9a-f]{32}$/.test(agency) || !/^[0-9a-f-]{36}$/i.test(String(b.sampleId ?? ''))) throw new Error('agencyId and sampleId are required.');
  if (b.mediaType !== 'video' && b.mediaType !== 'image') throw new Error('mediaType must be video or image.');
  const paths = Array.isArray(b.relativePaths) ? b.relativePaths.map(String) : [];
  if (paths.length === 0 || paths.length > 5) throw new Error('One to five files are required.');
  // Samples live in the agency's own sample folder; never read anything else.
  if (paths.some((p) => !p.startsWith(`${agency}/sample/`) || p.includes('..') || p.includes('\\'))) throw new Error('Invalid sample path.');
  return { agencyId: b.agencyId!, sampleId: b.sampleId!, mediaType: b.mediaType, relativePaths: paths };
}
