import { mkdir, readdir, stat } from 'node:fs/promises';
import path from 'node:path';
import { bundle } from '@remotion/bundler';
import { renderMedia, renderStill, selectComposition } from '@remotion/renderer';
import { config } from './config.js';
import { pickTrack } from './music.js';

export type PostFormat = 'Reel' | 'ImagePost' | 'Carousel' | 'Story';

export type RenderJob = {
  agencyId: string;
  campaignId: string;
  generationRound: number;
  concept: string;
  /** Defaults to Reel (older workflow payloads don't send it). */
  format: PostFormat;
  props: Record<string, unknown> & { musicMood?: string; musicUrl?: unknown; fallbackMusicUrl?: unknown; noMusic?: unknown; slides?: unknown[] };
};

/** Remotion composition per format; stills render to JPEG. */
export const COMPOSITIONS: Record<PostFormat, string> = {
  Reel: 'TourPromo',
  ImagePost: 'TourImagePost',
  Carousel: 'TourCarouselSlide',
  Story: 'TourStory',
};

const MAX_CAROUSEL_SLIDES = 10;

/** A file written into the shared media volume; the API turns these into MediaFiles. */
export type RenderedFile = {
  /** Relative to the media root, e.g. "renders/{agency}/{campaign}/round-1-value.mp4". */
  relativePath: string;
  contentType: 'video/mp4' | 'image/jpeg';
  role: 'Video' | 'Image' | 'Thumbnail';
  order: number;
  sizeBytes: number;
  width: number;
  height: number;
};

export type RenderResult = { files: RenderedFile[]; durationSeconds: number | null };

// ── Bundle cache ──────────────────────────────────────────────────────────────
// Bundling takes ~10-30 s, so it's done once and reused until a composition file changes
// (checked by mtime on every render — cheap, and works on bind mounts without file events).

let cached: { signature: string; serveUrl: string } | null = null;
let bundling: Promise<string> | null = null;

async function compositionSignature(dir: string): Promise<string> {
  let newest = 0;
  let count = 0;
  const walk = async (current: string) => {
    for (const entry of await readdir(current, { withFileTypes: true })) {
      if (entry.name === 'node_modules') continue;
      const full = path.join(current, entry.name);
      if (entry.isDirectory()) await walk(full);
      else {
        count++;
        newest = Math.max(newest, (await stat(full)).mtimeMs);
      }
    }
  };
  await walk(dir);
  return `${count}:${newest}`;
}

export async function getServeUrl(): Promise<string> {
  const signature = await compositionSignature(path.dirname(config.compositionEntry));
  if (cached?.signature === signature) return cached.serveUrl;

  bundling ??= (async () => {
    const started = Date.now();
    console.log('[bundle] bundling composition...');
    const serveUrl = await bundle({ entryPoint: config.compositionEntry });
    console.log(`[bundle] ready in ${((Date.now() - started) / 1000).toFixed(1)}s`);
    cached = { signature, serveUrl };
    return serveUrl;
  })().finally(() => {
    bundling = null;
  });
  return bundling;
}

/** Points backend-hosted URLs (logos, uploads) at the internal network address; no-op when unset/equal. */
function rewriteBackendUrls<T>(props: T): T {
  const { backendPublicUrl: from, backendInternalUrl: to } = config;
  if (!from || !to || from === to) return props;
  return JSON.parse(JSON.stringify(props).replaceAll(`"${from}/`, `"${to}/`)) as T;
}

/** Agency tracks are served by the API; anything else in the job is ignored (never fetch arbitrary URLs). */
const agencyTrack = (url: unknown): string | null =>
  typeof url === 'string' && config.backendInternalUrl && url.startsWith(`${config.backendInternalUrl}/media/`) ? url : null;

/**
 * The Reel's soundtrack: the agency's track the workflow picked, else a built-in track for the
 * idea's mood (stable per campaign), else the agency fallback track; null for a silent video.
 */
async function soundtrack(props: RenderJob['props'], seed: string): Promise<string | null> {
  if (props.noMusic === true) return null;
  const chosen = agencyTrack(props.musicUrl);
  if (chosen) return chosen;
  const builtIn = await pickTrack(props.musicMood, seed);
  if (builtIn) return `${config.internalBaseUrl}/audio/${builtIn}`;
  return agencyTrack(props.fallbackMusicUrl);
}

// ── Render queue ──────────────────────────────────────────────────────────────
// Rendering is CPU-bound and already parallel internally, so jobs run one at a time.

let queue: Promise<unknown> = Promise.resolve();
let pending = 0;

export const queueDepth = () => pending;

function enqueue<T>(task: () => Promise<T>): Promise<T> {
  pending++;
  const run = queue.then(task, task).finally(() => pending--);
  queue = run.catch(() => undefined);
  return run;
}

export function render(job: RenderJob): Promise<RenderResult> {
  return job.format === 'Reel' ? renderReel(job) : renderStills(job);
}

/** Image post / story: one JPEG. Carousel: one JPEG per slide (same composition, `slideIndex` prop). */
function renderStills(job: RenderJob): Promise<RenderResult> {
  return enqueue(async () => {
    const started = Date.now();
    const serveUrl = await getServeUrl();
    const inputProps = rewriteBackendUrls(job.props);
    const relativeDir = path.posix.join('renders', job.agencyId.replaceAll('-', '').toLowerCase(), job.campaignId);
    await mkdir(path.join(config.mediaRoot, relativeDir), { recursive: true });

    const slideCount = job.format === 'Carousel' ? Math.min(Math.max(job.props.slides?.length ?? 0, 1), MAX_CAROUSEL_SLIDES) : 1;
    const files: RenderedFile[] = [];
    for (let i = 0; i < slideCount; i++) {
      const props = job.format === 'Carousel' ? { ...inputProps, slideIndex: i } : inputProps;
      const composition = await selectComposition({ serveUrl, id: COMPOSITIONS[job.format], inputProps: props });
      const name = `round-${job.generationRound}-${job.concept.toLowerCase()}-${job.format.toLowerCase()}${job.format === 'Carousel' ? `-${i + 1}` : ''}.jpg`;
      const output = path.join(config.mediaRoot, relativeDir, name);
      await renderStill({
        composition,
        serveUrl,
        output,
        inputProps: props,
        imageFormat: 'jpeg', // Instagram rejects PNG
        jpegQuality: 90,
        timeoutInMilliseconds: 60_000,
        licenseKey: config.licenseKey,
      });
      files.push({
        relativePath: path.posix.join(relativeDir, name),
        contentType: 'image/jpeg',
        role: 'Image',
        order: i,
        sizeBytes: (await stat(output)).size,
        width: composition.width,
        height: composition.height,
      });
    }
    console.log(`[render] done ${job.concept} ${job.format} (${files.length} image${files.length > 1 ? 's' : ''}) in ${((Date.now() - started) / 1000).toFixed(1)}s`);
    return { files, durationSeconds: null };
  });
}

function renderReel(job: RenderJob): Promise<RenderResult> {
  return enqueue(async () => {
    const started = Date.now();
    const serveUrl = await getServeUrl();

    const props = rewriteBackendUrls(job.props);
    const inputProps = { ...props, musicUrl: await soundtrack(props, job.campaignId) };

    // renders/{agency without dashes}/{campaign}/… — the API only accepts files below the
    // campaign agency's own folder.
    const relativeDir = path.posix.join('renders', job.agencyId.replaceAll('-', '').toLowerCase(), job.campaignId);
    const baseName = `round-${job.generationRound}-${job.concept.toLowerCase()}`;
    await mkdir(path.join(config.mediaRoot, relativeDir), { recursive: true });
    const videoPath = path.join(config.mediaRoot, relativeDir, `${baseName}.mp4`);
    const thumbnailPath = path.join(config.mediaRoot, relativeDir, `${baseName}.jpg`);

    const composition = await selectComposition({ serveUrl, id: COMPOSITIONS.Reel, inputProps });

    let lastLogged = -1;
    await renderMedia({
      composition,
      serveUrl,
      codec: 'h264',
      outputLocation: videoPath,
      inputProps,
      concurrency: config.concurrency,
      // Remote stock media can be slow to load; this bounds each delayRender().
      timeoutInMilliseconds: 60_000,
      licenseKey: config.licenseKey,
      onProgress: ({ progress }) => {
        const pct = Math.floor(progress * 10) * 10;
        if (pct !== lastLogged) {
          lastLogged = pct;
          console.log(`[render] ${job.campaignId} r${job.generationRound} ${job.concept}: ${pct}%`);
        }
      },
    });

    await renderStill({
      composition,
      serveUrl,
      output: thumbnailPath,
      inputProps,
      frame: Math.min(composition.durationInFrames - 1, Math.round(composition.fps * 1.5)),
      imageFormat: 'jpeg',
      licenseKey: config.licenseKey,
    });

    console.log(`[render] done ${baseName} in ${((Date.now() - started) / 1000).toFixed(1)}s`);
    const file = async (fullPath: string, contentType: RenderedFile['contentType'], role: RenderedFile['role']): Promise<RenderedFile> => ({
      relativePath: path.posix.join(relativeDir, path.basename(fullPath)),
      contentType,
      role,
      order: 0,
      sizeBytes: (await stat(fullPath)).size,
      width: composition.width,
      height: composition.height,
    });
    return {
      files: [await file(videoPath, 'video/mp4', 'Video'), await file(thumbnailPath, 'image/jpeg', 'Thumbnail')],
      durationSeconds: composition.durationInFrames / composition.fps,
    };
  });
}
