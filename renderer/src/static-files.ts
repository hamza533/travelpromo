import { createReadStream } from 'node:fs';
import { stat } from 'node:fs/promises';
import type { IncomingMessage, ServerResponse } from 'node:http';
import path from 'node:path';

const CONTENT_TYPES: Record<string, string> = {
  '.mp4': 'video/mp4',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.png': 'image/png',
  '.mp3': 'audio/mpeg',
  '.m4a': 'audio/mp4',
  '.wav': 'audio/wav',
  '.ogg': 'audio/ogg',
};

/**
 * Serves a file below `root` with HTTP Range support — browsers need 206 responses to seek
 * in <video>, and Meta's fetchers use ranges too. Returns false when nothing was found.
 */
export async function serveFile(req: IncomingMessage, res: ServerResponse, root: string, relativePath: string): Promise<boolean> {
  const filePath = path.resolve(root, decodeURIComponent(relativePath));
  if (!filePath.startsWith(path.resolve(root) + path.sep)) return false; // path traversal

  const info = await stat(filePath).catch(() => null);
  if (!info?.isFile()) return false;

  const headers: Record<string, string> = {
    'Content-Type': CONTENT_TYPES[path.extname(filePath).toLowerCase()] ?? 'application/octet-stream',
    'Accept-Ranges': 'bytes',
    'Cache-Control': 'public, max-age=3600',
    // The review UI and the Remotion Player load these cross-origin.
    'Access-Control-Allow-Origin': '*',
  };

  const range = /^bytes=(\d*)-(\d*)$/.exec(req.headers.range ?? '');
  if (range && (range[1] || range[2])) {
    const start = range[1] ? Number(range[1]) : Math.max(0, info.size - Number(range[2]));
    const end = range[1] && range[2] ? Math.min(Number(range[2]), info.size - 1) : info.size - 1;
    if (start > end || start >= info.size) {
      res.writeHead(416, { 'Content-Range': `bytes */${info.size}` }).end();
      return true;
    }
    res.writeHead(206, { ...headers, 'Content-Range': `bytes ${start}-${end}/${info.size}`, 'Content-Length': String(end - start + 1) });
    if (req.method === 'HEAD') res.end();
    else createReadStream(filePath, { start, end }).pipe(res);
    return true;
  }

  res.writeHead(200, { ...headers, 'Content-Length': String(info.size) });
  if (req.method === 'HEAD') res.end();
  else createReadStream(filePath).pipe(res);
  return true;
}
