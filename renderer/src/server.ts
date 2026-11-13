import { createWriteStream } from 'node:fs';
import { rm } from 'node:fs/promises';
import { createServer, type IncomingMessage, type ServerResponse } from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { Transform } from 'node:stream';
import { pipeline } from 'node:stream/promises';
import { ensureBrowser } from '@remotion/renderer';
import { config } from './config.js';
import { isUuid, parseMediaJob, parseSampleJob, processMedia, sampleFrames, storeAiClip, type MediaJob, type SampleJob } from './media.js';
import { COMPOSITIONS, getServeUrl, queueDepth, render, type PostFormat, type RenderJob } from './render.js';
import { countTracks } from './music.js';
import { serveFile } from './static-files.js';

// POST /renders   — synchronous render (n8n waits for it), returns { files: RenderedFile[], durationSeconds }
// POST /media/process — normalize a media-library upload, returns { width, height, files, frames }
// POST /samples/frames — frames of a sample post for the AI to read its style
// POST /ai-clips?agencyId=&clipId= — raw MP4 body (an AI-generated clip) → normalized into the agency's media folder
// GET  /media/*   — legacy renders (pre media storage); new ones are served by the API
// GET  /audio/*   — music library (used by the headless browser while rendering)
// GET  /health

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const CONCEPTS = new Set(['Adventure', 'Luxury', 'Value']);
const MAX_BODY_BYTES = 1024 * 1024;
/** An AI clip is at most 15 s; even 4K stays well below this. */
const MAX_CLIP_BYTES = 200 * 1024 * 1024;

let ready = false;

const sendJson = (res: ServerResponse, status: number, body: unknown) =>
  res.writeHead(status, { 'Content-Type': 'application/json' }).end(JSON.stringify(body));

async function readJson(req: IncomingMessage): Promise<unknown> {
  const chunks: Buffer[] = [];
  let size = 0;
  for await (const chunk of req) {
    size += chunk.length;
    if (size > MAX_BODY_BYTES) throw new Error('Request body too large.');
    chunks.push(chunk);
  }
  return JSON.parse(Buffer.concat(chunks).toString('utf8'));
}

/** Streams a raw request body to disk, refusing anything larger than `limit`. */
async function receiveFile(req: IncomingMessage, file: string, limit: number): Promise<void> {
  let size = 0;
  const guard = new Transform({
    transform(chunk: Buffer, _encoding, callback) {
      size += chunk.length;
      callback(size > limit ? new Error(`Clip larger than ${limit / 1024 / 1024} MB.`) : null, chunk);
    },
  });
  await pipeline(req, guard, createWriteStream(file));
  if (size === 0) throw new Error('Empty body.');
}

function parseJob(body: unknown): RenderJob {
  const job = body as Partial<RenderJob> & { composition?: string };
  if (!job || typeof job !== 'object') throw new Error('Body must be a JSON object.');
  if (!UUID.test(String(job.agencyId))) throw new Error('agencyId must be a UUID.');
  if (!UUID.test(String(job.campaignId))) throw new Error('campaignId must be a UUID.');
  if (!Number.isInteger(job.generationRound) || job.generationRound! < 1) throw new Error('generationRound must be a positive integer.');
  if (!CONCEPTS.has(String(job.concept))) throw new Error(`concept must be one of ${[...CONCEPTS].join(', ')}.`);
  const format = (job.format ?? 'Reel') as PostFormat;
  if (!(format in COMPOSITIONS)) throw new Error(`format must be one of ${Object.keys(COMPOSITIONS).join(', ')}.`);
  if (job.composition && job.composition !== COMPOSITIONS[format]) throw new Error(`Composition "${job.composition}" doesn't match format ${format}.`);
  const props = job.props as RenderJob['props'] | undefined;
  if (!props || !Array.isArray(props.media)) throw new Error('props.media must be an array.');
  return { agencyId: job.agencyId!, campaignId: job.campaignId!, generationRound: job.generationRound!, concept: job.concept!, format, props };
}

const server = createServer(async (req, res) => {
  const url = new URL(req.url ?? '/', 'http://localhost');
  try {
    if (req.method === 'GET' && url.pathname === '/health') {
      // musicTracks: built-in soundtracks found; 0 means Reels are silent unless the agency uploads music.
      return sendJson(res, ready ? 200 : 503, { ready, queued: queueDepth(), musicTracks: await countTracks() });
    }

    if (req.method === 'POST' && url.pathname === '/renders') {
      let job: RenderJob;
      try {
        job = parseJob(await readJson(req));
      } catch (error) {
        return sendJson(res, 400, { error: (error as Error).message });
      }
      const result = await render(job);
      return sendJson(res, 200, result);
    }

    if (req.method === 'POST' && url.pathname === '/media/process') {
      let job: MediaJob;
      try {
        job = parseMediaJob(await readJson(req));
      } catch (error) {
        return sendJson(res, 400, { error: (error as Error).message });
      }
      try {
        return sendJson(res, 200, await processMedia(job));
      } catch (error) {
        // Unreadable/corrupt uploads: a clear message for the user, not a 500.
        console.warn('[media]', job.assetId, (error as Error).message);
        return sendJson(res, 422, { error: (error as Error).message });
      }
    }

    if (req.method === 'POST' && url.pathname === '/samples/frames') {
      let job: SampleJob;
      try {
        job = parseSampleJob(await readJson(req));
      } catch (error) {
        return sendJson(res, 400, { error: (error as Error).message });
      }
      try {
        return sendJson(res, 200, await sampleFrames(job));
      } catch (error) {
        console.warn('[sample]', job.sampleId, (error as Error).message);
        return sendJson(res, 422, { error: (error as Error).message });
      }
    }

    if (req.method === 'POST' && url.pathname === '/ai-clips') {
      const agencyId = url.searchParams.get('agencyId');
      const clipId = url.searchParams.get('clipId');
      if (!isUuid(agencyId) || !isUuid(clipId)) return sendJson(res, 400, { error: 'agencyId and clipId must be UUIDs.' });
      const temp = path.join(os.tmpdir(), `ai-${clipId}.mp4`);
      try {
        await receiveFile(req, temp, MAX_CLIP_BYTES);
      } catch (error) {
        await rm(temp, { force: true });
        return sendJson(res, 413, { error: (error as Error).message });
      }
      try {
        return sendJson(res, 200, await storeAiClip(agencyId!, clipId!, temp));
      } catch (error) {
        console.warn('[ai-clip]', clipId, (error as Error).message);
        return sendJson(res, 422, { error: (error as Error).message });
      } finally {
        await rm(temp, { force: true });
      }
    }

    if ((req.method === 'GET' || req.method === 'HEAD') && url.pathname.startsWith('/media/')) {
      if (await serveFile(req, res, config.legacyRendersDir, url.pathname.slice('/media/'.length))) return;
    }
    if ((req.method === 'GET' || req.method === 'HEAD') && url.pathname.startsWith('/audio/')) {
      if (await serveFile(req, res, config.audioDir, url.pathname.slice('/audio/'.length))) return;
    }

    sendJson(res, 404, { error: 'Not found' });
  } catch (error) {
    console.error('[server]', error);
    if (!res.headersSent) sendJson(res, 500, { error: (error as Error).message });
  }
});

// A synchronous render can take several minutes; don't let Node cut the socket.
server.requestTimeout = 0;
server.headersTimeout = 60_000;

server.listen(config.port, () => console.log(`[server] listening on :${config.port}, writing renders to ${config.mediaRoot}/renders`));

// Download Chrome Headless Shell on first start (cached in node_modules), then pre-bundle so
// the first render doesn't pay for it.
(async () => {
  await ensureBrowser();
  await getServeUrl();
  ready = true;
  console.log('[server] ready');
})().catch((error) => {
  console.error('[server] startup failed', error);
  process.exitCode = 1;
});
