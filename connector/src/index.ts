#!/usr/bin/env node
// TravelPromo connector: an MCP server that runs on the agency's computer and lets an AI assistant
// (Claude Desktop, Claude Code, Cursor, Codex…) work with TravelPromo. It reads tours and the media
// library, looks at photos and videos in the folders the agency shared, uploads them, and makes
// post drafts — written by the assistant, or by TravelPromo's own AI. Drafts land in the studio for
// the team to review. Scheduling and publishing exist only when the access key allows them.
//
// Settings (environment): TRAVELPROMO_URL, TRAVELPROMO_KEY (or TRAVELPROMO_KEY_FILE), TRAVELPROMO_FOLDERS (";"-separated),
// optional TRAVELPROMO_FFMPEG (path to ffmpeg for video frames).
//
// stdout carries the protocol: log only to stderr.
import { readFile, stat } from 'node:fs/promises';
import path from 'node:path';
import { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js';
import { StdioServerTransport } from '@modelcontextprotocol/sdk/server/stdio.js';
import type { CallToolResult } from '@modelcontextprotocol/sdk/types.js';
import { z } from 'zod';
import { TravelPromo, type Access } from './api.js';
import { kindOf, LocalFolders, MAX_BYTES, parseFolders, UserError } from './files.js';
import { hasFfmpeg, localPhoto, photoDetails, remotePicture, videoDetails, videoFrames } from './images.js';

const VERSION = '0.1.0';
const log = (...args: unknown[]) => console.error('[travelpromo]', ...args);

// ── Types (the parts of TravelPromo's answers the tools use) ──────────────────

type Tour = { id: string; title: string; destination: string; durationDays: number; priceFrom: number; currency: string; priceBasis: string; itinerary: string; highlights: string[]; targetAudience: string | null; folderId?: string | null };
type Media = { id: string; type: 'Photo' | 'Video'; status: string; title: string; originalFileName: string; tags: string[]; aiTags: string[]; aiDescription: string | null; url: string; posterUrl: string | null; width: number | null; height: number | null; durationSeconds: number | null; folderId?: string | null };
type Folder = { id: string; section: string; name: string; itemCount: number };
type Music = { id: string; title: string; mood: string; url: string };
type PostAsset = { role: 'Video' | 'Image' | 'Thumbnail'; order: number; url: string };
type Publication = { id: string; pageName: string; platforms: string[]; status: string; scheduledForUtc: string; lastError: string | null };
type Post = { id: string; campaignId: string; campaignTitle: string; generationRound: number; format: string; concept: string; headline: string; caption: string; hashtags: string[]; status: string; durationSeconds: number | null; assets: PostAsset[]; publications: Publication[]; fromTool: string | null };
type Campaign = { id: string; title: string; status: string; generationRound: number; lastError: string | null; formats: string[]; posts: Post[] };
type CampaignStatus = { id: string; status: string; generationRound: number; lastError: string | null };
type MetaAccount = { id: string; pageName: string; instagramBusinessAccountId: string | null; revokedAt: string | null; tokenExpiresAt: string | null };

// ── Results ───────────────────────────────────────────────────────────────────

const text = (value: string): CallToolResult => ({ content: [{ type: 'text', text: value }] });
const json = (value: unknown): CallToolResult => text(JSON.stringify(value, null, 1));

/** Runs a tool; problems come back as a readable message instead of a crash. */
function tool<A>(handler: (args: A) => Promise<CallToolResult>) {
  return async (args: A): Promise<CallToolResult> => {
    try {
      return await handler(args);
    } catch (error) {
      if (!(error instanceof UserError)) log(error);
      return { isError: true, content: [{ type: 'text', text: error instanceof Error ? error.message : String(error) }] };
    }
  };
}

const short = (value: string | null | undefined, max = 160) => (value && value.length > max ? `${value.slice(0, max - 1)}…` : value ?? null);
const mb = (bytes: number) => `${(bytes / 1024 / 1024).toFixed(1)} MB`;

const mediaSummary = (m: Media) => ({
  id: m.id,
  type: m.type,
  status: m.status,
  title: m.title,
  file: m.originalFileName,
  size: m.width && m.height ? `${m.width}x${m.height}` : undefined,
  seconds: m.durationSeconds ?? undefined,
  tags: [...new Set([...m.tags, ...m.aiTags])].slice(0, 10),
  description: short(m.aiDescription),
  folderId: m.folderId ?? null,
});

const postSummary = (p: Post) => ({
  id: p.id,
  format: p.format,
  slot: p.concept,
  status: p.status,
  from: p.fromTool ?? 'TravelPromo AI',
  headline: p.headline,
  caption: short(p.caption, 400),
  hashtags: p.hashtags,
  previews: p.assets.filter((a) => a.role !== 'Video').sort((a, b) => a.order - b.order).map((a) => a.url),
  video: p.assets.find((a) => a.role === 'Video')?.url,
  publications: p.publications.map((x) => ({ id: x.id, page: x.pageName, platforms: x.platforms, status: x.status, at: x.scheduledForUtc, problem: x.lastError })),
});

// ── Client names → the "From …" badge on drafts ───────────────────────────────

function toolNameFrom(client: string | undefined): string | undefined {
  const name = (client ?? '').toLowerCase();
  if (name.includes('claude-code') || name.includes('claude code')) return 'Claude Code';
  if (name.includes('claude')) return 'Claude';
  if (name.includes('cursor')) return 'Cursor';
  if (name.includes('codex')) return 'Codex';
  if (name.includes('antigravity')) return 'Antigravity';
  if (name.includes('gemini')) return 'Gemini';
  if (name.includes('windsurf')) return 'Windsurf';
  if (name.includes('copilot') || name.includes('vscode') || name.includes('visual studio code')) return 'VS Code';
  return undefined;
}

// ── Start ─────────────────────────────────────────────────────────────────────

const url = process.env.TRAVELPROMO_URL?.trim() || 'http://localhost:5000';
// The key itself, or a file holding it (keeps it out of assistant settings files people share).
let key = process.env.TRAVELPROMO_KEY?.trim();
if (!key && process.env.TRAVELPROMO_KEY_FILE?.trim()) {
  try {
    key = (await readFile(process.env.TRAVELPROMO_KEY_FILE.trim(), 'utf8')).trim();
  } catch (error) {
    log(`Couldn't read TRAVELPROMO_KEY_FILE: ${(error as Error).message}`);
  }
}
if (!key || !key.startsWith('tp_')) {
  log('TRAVELPROMO_KEY is missing. Create an access key in TravelPromo → Settings → Connected tools and add it to this assistant\'s settings (or put it in a file and set TRAVELPROMO_KEY_FILE).');
  process.exit(1);
}

const api = new TravelPromo(url, key);
// Shared folders: the setting, plus any given as arguments (the Claude Desktop extension passes its folder picker that way).
const folders = await LocalFolders.open([...parseFolders(process.env.TRAVELPROMO_FOLDERS), ...process.argv.slice(2).filter(Boolean).map((f) => path.resolve(f))]);
if (folders.missing.length) log('These shared folders were not found and are ignored:', folders.missing.join(', '));

// What this key may do decides which tools exist. If TravelPromo can't be reached yet, offer the
// draft tools and let the server refuse what the key doesn't allow.
let access: Access | null = null;
try {
  access = await api.get<Access>('/access-keys/current');
  log(`Connected to ${access.agencyName} as ${access.personName} (${access.role}).`);
} catch (error) {
  log((error as Error).message);
}
const canDraft = access?.canCreateDrafts ?? true;
const canSchedule = access?.canSchedule ?? false;
const canPublish = access?.canPublish ?? false;

const server = new McpServer(
  { name: 'travelpromo', title: 'TravelPromo', version: VERSION },
  {
    instructions: [
      'TravelPromo makes social posts (Reels, image posts, carousels, stories) for a tour and travel agency, with the agency\'s brand kit.',
      'Start with agency_overview. Posts always belong to a saved tour (list_tours, or create_tour).',
      'Two ways to make drafts: (1) write them yourself with create_posts_from_copy, choosing media from the library (upload local files first with upload_local_files);',
      '(2) let TravelPromo\'s AI write them with generate_posts. Then call wait_for_drafts and view_post to check the result.',
      'Use view_local_image / view_local_video to look at the agency\'s own photos and videos before choosing them, and match the agency\'s language, tone and call to action.',
      'Only state facts from the tour (prices, days, inclusions). Drafts are reviewed by the team in the studio before anything is posted.',
      canSchedule || canPublish
        ? 'This key may also schedule or publish. Never do that unless the user clearly asked for it in this conversation, and confirm the page, platforms, time and caption with them first.'
        : 'This key cannot schedule or publish; the team does that in TravelPromo.',
    ].join(' '),
  },
);

const readOnly = { readOnlyHint: true, openWorldHint: false } as const;

// ── Agency ────────────────────────────────────────────────────────────────────

server.registerTool(
  'agency_overview',
  {
    title: 'Agency overview',
    description: 'Who you are working for: the agency, its brand colors and font, writing preferences (language, tone, emojis, hashtags, call to action, time zone), storage left, what this access key may do, and the local folders shared with you.',
    inputSchema: {},
    annotations: readOnly,
  },
  tool(async () => {
    const [me, settings, brand, storage] = await Promise.all([
      api.get<Access>('/access-keys/current'),
      api.get<{ profile: Record<string, unknown>; preferences: Record<string, unknown> }>('/settings'),
      api.get<Record<string, unknown>>('/brand-kit'),
      api.get<{ usedBytes: number; quotaBytes: number }>('/settings/storage'),
    ]);
    return json({
      agency: settings.profile,
      you: { name: me.personName, role: me.role, accessKey: me.keyName },
      thisKeyMay: { read: true, uploadAndMakeDrafts: me.canCreateDrafts, schedule: me.canSchedule, publish: me.canPublish },
      writing: settings.preferences,
      brandKit: { primaryColor: brand.primaryColor, secondaryColor: brand.secondaryColor, accentColor: brand.accentColor, font: brand.fontFamily, hasLogo: Boolean(brand.logoUrl) },
      storage: { used: mb(storage.usedBytes), limit: mb(storage.quotaBytes), free: mb(Math.max(storage.quotaBytes - storage.usedBytes, 0)) },
      sharedFolders: folders.roots,
      videoFrames: (await hasFfmpeg()) ? 'available' : 'not available (ffmpeg not installed)',
    });
  }),
);

// ── Tours ─────────────────────────────────────────────────────────────────────

server.registerTool(
  'list_tours',
  {
    title: 'List tours',
    description: 'The agency\'s saved tours (packages). Every post is made for one tour.',
    inputSchema: { search: z.string().optional().describe('Words in the title or destination') },
    annotations: readOnly,
  },
  tool(async ({ search }) => {
    const tours = await api.get<Tour[]>('/tours', { search });
    return json(tours.map((t) => ({ id: t.id, title: t.title, destination: t.destination, days: t.durationDays, price: `${t.priceFrom} ${t.currency} ${t.priceBasis === 'Total' ? 'total' : 'per person'}` })));
  }),
);

server.registerTool(
  'get_tour',
  {
    title: 'Get a tour',
    description: 'A tour\'s full details: itinerary, highlights, price and audience. Read this before writing posts about it.',
    inputSchema: { tourId: z.string().uuid() },
    annotations: readOnly,
  },
  tool(async ({ tourId }) => json(await api.get<Tour>(`/tours/${tourId}`))),
);

if (canDraft) {
  server.registerTool(
    'create_tour',
    {
      title: 'Create a tour',
      description: 'Saves a new tour (package) so posts can be made for it. Only use details the user gave you.',
      inputSchema: {
        title: z.string().max(200),
        destination: z.string().max(200),
        durationDays: z.number().int().min(1).max(60),
        priceFrom: z.number().positive(),
        currency: z.string().length(3).describe('ISO code, e.g. USD, PKR, EUR'),
        priceBasis: z.enum(['PerPerson', 'Total']).default('PerPerson'),
        itinerary: z.string().max(20000).describe('Day by day, as the agency describes it'),
        highlights: z.array(z.string().max(200)).max(10).default([]),
        targetAudience: z.string().max(500).optional(),
      },
      annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: false },
    },
    tool(async (args) => {
      const tour = await api.post<Tour>('/tours', args);
      return json({ created: true, id: tour.id, title: tour.title });
    }),
  );
}

// ── Local files ───────────────────────────────────────────────────────────────

server.registerTool(
  'browse_local_folder',
  {
    title: 'Browse a local folder',
    description: 'Lists the photos, videos and music files in a folder shared from this computer (newest first), with their subfolders. Leave the path empty for the first shared folder.',
    inputSchema: {
      path: z.string().default('').describe('A shared folder, a folder inside one, or a path relative to a shared folder'),
      recursive: z.boolean().default(false).describe('Include files in subfolders'),
      kind: z.enum(['photo', 'video', 'audio']).optional(),
      limit: z.number().int().min(1).max(1000).default(200),
    },
    annotations: readOnly,
  },
  tool(async ({ path: folder, recursive, kind, limit }) => {
    const result = await folders.list(folder, { recursive, limit, kinds: kind ? [kind] : undefined });
    const files = await Promise.all(
      result.files.map(async (f) => ({
        path: f.path,
        kind: f.kind,
        size: mb(f.bytes),
        modified: f.modified.slice(0, 10),
        ...(f.kind === 'photo' && result.files.length <= 60 ? await photoDetails(f.path) : {}),
        tooLargeToUpload: f.bytes > MAX_BYTES[f.kind] || undefined,
      })),
    );
    return json({ folder: result.folder, subfolders: result.subfolders, files, moreNotShown: result.skipped || undefined, otherSharedFolders: folders.roots.filter((r) => r !== result.folder) });
  }),
);

server.registerTool(
  'view_local_image',
  {
    title: 'Look at a local photo',
    description: 'Shows you a photo from a shared folder (shrunk), so you can judge whether it fits a post.',
    inputSchema: {
      path: z.string(),
      maxSize: z.number().int().min(256).max(1568).default(1024).describe('Longest side in pixels'),
    },
    annotations: readOnly,
  },
  tool(async ({ path: file, maxSize }) => {
    const real = await folders.resolve(file);
    if (kindOf(real) !== 'photo') throw new UserError('That is not a JPEG, PNG or WebP photo.');
    const picture = await localPhoto(real, maxSize);
    const details = await photoDetails(real);
    return {
      content: [
        { type: 'image', data: picture.data, mimeType: picture.mimeType },
        { type: 'text', text: `${path.basename(real)}${details.width ? ` · ${details.width}x${details.height}` : ''}` },
      ],
    };
  }),
);

server.registerTool(
  'view_local_video',
  {
    title: 'Look at a local video',
    description: 'Shows you a few frames spread over a video from a shared folder, with its length. Needs ffmpeg on this computer.',
    inputSchema: {
      path: z.string(),
      frames: z.number().int().min(1).max(8).default(4),
      maxSize: z.number().int().min(256).max(1024).default(640),
    },
    annotations: readOnly,
  },
  tool(async ({ path: file, frames, maxSize }) => {
    const real = await folders.resolve(file);
    if (kindOf(real) !== 'video') throw new UserError('That is not an MP4, MOV or WebM video.');
    const result = await videoFrames(real, frames, maxSize);
    const details = await videoDetails(real);
    return {
      content: [
        ...result.frames.map((f) => ({ type: 'image' as const, data: f.data, mimeType: f.mimeType })),
        {
          type: 'text',
          text: `${path.basename(real)} · ${result.seconds ? `${result.seconds.toFixed(1)} s` : 'length unknown'}${details.width ? ` · ${details.width}x${details.height}` : ''} · frames at ${result.frames.map((f) => `${f.at}s`).join(', ')}`,
        },
      ],
    };
  }),
);

if (canDraft) {
  server.registerTool(
    'upload_local_files',
    {
      title: 'Upload local files',
      description: 'Uploads photos and videos from shared folders into the media library (optionally into a library folder, created if it doesn\'t exist), and MP3/M4A files as music. The library tags and describes each upload within a minute or two; check with list_media (status Ready) before using them in posts.',
      inputSchema: {
        paths: z.array(z.string()).min(1).max(50).describe('Files, or folders to upload every photo and video in'),
        libraryFolder: z.string().max(80).optional().describe('Media library folder name to put them in'),
        title: z.string().max(200).optional().describe('Title for every file (default: the file name)'),
        tags: z.array(z.string().max(40)).max(20).optional(),
        musicMood: z.enum(['Upbeat', 'Cinematic', 'Chill', 'Epic', 'Romantic']).default('Upbeat').describe('For music files'),
      },
      annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: false },
    },
    tool(async ({ paths, libraryFolder, title, tags, musicMood }) => {
      // Expand folders, check every file before sending anything.
      const files: string[] = [];
      for (const p of paths) {
        const real = await folders.resolve(p);
        if ((await stat(real)).isDirectory()) {
          const listing = await folders.list(real, { limit: 200, kinds: ['photo', 'video'] });
          files.push(...listing.files.map((f) => f.path));
        } else files.push(real);
      }
      const unique = [...new Set(files)].slice(0, 100);
      const problems: string[] = [];
      for (const f of unique) {
        const kind = kindOf(f);
        if (!kind) problems.push(`${path.basename(f)}: not a photo (JPEG, PNG, WebP), video (MP4, MOV, WebM) or music file (MP3, M4A)`);
        else if ((await stat(f)).size > MAX_BYTES[kind]) problems.push(`${path.basename(f)}: larger than ${mb(MAX_BYTES[kind])}`);
      }
      if (problems.length) throw new UserError(`Nothing was uploaded. Fix these first:\n- ${problems.join('\n- ')}`);

      let folderId: string | undefined;
      if (libraryFolder?.trim()) {
        const existing = (await api.get<Folder[]>('/folders', { section: 'Media' })).find((f) => f.name.toLowerCase() === libraryFolder.trim().toLowerCase());
        folderId = existing?.id ?? (await api.post<Folder>('/folders', { section: 'Media', name: libraryFolder.trim() })).id;
      }

      const uploaded: unknown[] = [];
      const failed: string[] = [];
      for (const f of unique) {
        try {
          if (kindOf(f) === 'audio') {
            const track = await api.upload<Music>('/music', f, { title: title ?? path.parse(f).name, mood: musicMood });
            uploaded.push({ file: path.basename(f), musicTrackId: track.id, mood: track.mood });
          } else {
            const asset = await api.upload<Media>('/media', f, { title, tags: tags?.join(','), folderId });
            uploaded.push({ file: path.basename(f), mediaId: asset.id, type: asset.type, status: asset.status });
          }
        } catch (error) {
          failed.push(`${path.basename(f)}: ${(error as Error).message}`);
          if (/storage|space|full/i.test((error as Error).message)) break; // out of room: stop, never delete
        }
      }
      return json({ uploaded, failed: failed.length ? failed : undefined, libraryFolderId: folderId });
    }),
  );
}

// ── Media library ─────────────────────────────────────────────────────────────

server.registerTool(
  'list_media',
  {
    title: 'List library media',
    description: 'Photos and videos in the TravelPromo media library, with their tags and AI descriptions. Use the ids in posts.',
    inputSchema: {
      search: z.string().optional(),
      tag: z.string().optional(),
      type: z.enum(['Photo', 'Video']).optional(),
      folderId: z.string().optional().describe('A library folder id, or "unfiled"'),
      readyOnly: z.boolean().default(true),
      limit: z.number().int().min(1).max(200).default(60),
    },
    annotations: readOnly,
  },
  tool(async ({ search, tag, type, folderId, readyOnly, limit }) => {
    const media = await api.get<Media[]>('/media', { search, tag, type, folder: folderId, status: readyOnly ? 'Ready' : undefined });
    return json({ count: media.length, items: media.slice(0, limit).map(mediaSummary) });
  }),
);

server.registerTool(
  'list_media_folders',
  {
    title: 'List library folders',
    description: 'The media library\'s folders and how many items each holds.',
    inputSchema: {},
    annotations: readOnly,
  },
  tool(async () => json((await api.get<Folder[]>('/folders', { section: 'Media' })).map((f) => ({ id: f.id, name: f.name, items: f.itemCount })))),
);

server.registerTool(
  'view_media',
  {
    title: 'Look at library media',
    description: 'Shows you a photo from the media library, or a video\'s cover frame.',
    inputSchema: { mediaId: z.string().uuid(), maxSize: z.number().int().min(256).max(1568).default(1024) },
    annotations: readOnly,
  },
  tool(async ({ mediaId, maxSize }) => {
    const media = (await api.get<Media[]>('/media')).find((m) => m.id === mediaId);
    if (!media) throw new UserError('No media with that id.');
    const source = media.type === 'Video' ? media.posterUrl : media.url;
    if (!source) throw new UserError('This video has no cover frame yet (still processing).');
    const picture = await remotePicture(source, maxSize);
    return { content: [{ type: 'image', data: picture.data, mimeType: picture.mimeType }, { type: 'text', text: JSON.stringify(mediaSummary(media)) }] };
  }),
);

server.registerTool(
  'list_music',
  {
    title: 'List music',
    description: 'The agency\'s own music tracks for Reels, with their mood.',
    inputSchema: {},
    annotations: readOnly,
  },
  tool(async () => json((await api.get<Music[]>('/music')).map((m) => ({ id: m.id, title: m.title, mood: m.mood })))),
);

// ── Making drafts ─────────────────────────────────────────────────────────────

const slide = z.object({
  kind: z.enum(['cover', 'highlight', 'offer']),
  title: z.string().max(60),
  text: z.string().max(160).optional(),
});

const suppliedPost = z.object({
  format: z.enum(['Reel', 'ImagePost', 'Carousel', 'Story']),
  headline: z.string().max(120).describe('Reel: the opening hook. Image post, carousel, story: the main line on the picture.'),
  caption: z.string().max(2200).optional().describe('The post text (not for stories). No hashtags here.'),
  hashtags: z.array(z.string()).max(30).optional(),
  mediaAssetIds: z.array(z.string().uuid()).min(1).max(10).describe('Library media in order. Reel: 1-8 (one scene each). Image post and story: 1-3 (the first is shown). Carousel: one per card, reused if fewer.'),
  callToAction: z.string().max(40).optional().describe('Short, e.g. "Book now" (default: the agency\'s)'),
  reelLines: z.array(z.string().max(60)).max(8).optional().describe('Reel: short lines shown one per scene'),
  bullets: z.array(z.string().max(60)).max(3).optional().describe('Image post: up to 3 selling points'),
  slides: z.array(slide).min(2).max(10).optional().describe('Carousel: cover first, offer last, highlights between'),
  musicMood: z.enum(['upbeat', 'cinematic', 'chill', 'epic', 'romantic']).optional().describe('Reel music'),
});

if (canDraft) {
  server.registerTool(
    'create_posts_from_copy',
    {
      title: 'Make drafts from your own copy',
      description: 'Turns posts you wrote into designed drafts: TravelPromo lays out your words on the chosen library media with the agency\'s brand kit and renders them (images in seconds, Reels in a few minutes). Up to 3 posts per format, 12 in all. The media must be Ready in the library (upload local files first). Then call wait_for_drafts.',
      inputSchema: {
        tourId: z.string().uuid(),
        posts: z.array(suppliedPost).min(1).max(12),
        music: z.enum(['Auto', 'Track', 'None']).default('Auto').describe('Reels: the agency\'s track for each mood (Auto), one chosen track, or silent'),
        musicTrackId: z.string().uuid().optional(),
      },
      annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: false },
    },
    tool(async ({ tourId, posts, music, musicTrackId }) => {
      const toolName = toolNameFrom(server.server.getClientVersion()?.name);
      const result = await api.post<CampaignStatus>('/campaigns/from-copy', { tourId, posts, musicMode: music, musicTrackId, toolName });
      return json({ campaignId: result.id, status: result.status, next: 'Call wait_for_drafts with this campaignId.' });
    }),
  );

  server.registerTool(
    'generate_posts',
    {
      title: 'Let TravelPromo\'s AI make drafts',
      description: 'TravelPromo\'s own AI writes three ideas per format for a tour and builds them from the agency\'s media (and free stock footage, unless you choose my-media). Takes a few minutes; then call wait_for_drafts.',
      inputSchema: {
        tourId: z.string().uuid(),
        formats: z.array(z.enum(['Reel', 'ImagePost', 'Carousel', 'Story'])).min(1).max(4).default(['Reel']),
        media: z.enum(['my-media', 'blend', 'stock']).default('blend').describe('my-media: only the agency\'s library; blend: library first, stock fills gaps; stock: stock footage only'),
        mediaAssetIds: z.array(z.string().uuid()).max(60).optional().describe('Use these library items (else the best matches from the library or folder)'),
        libraryFolderId: z.string().uuid().optional(),
        reelStyle: z.enum(['Videos', 'BestMatch', 'Photos']).default('Videos'),
        music: z.enum(['Auto', 'Track', 'None']).default('Auto'),
        musicTrackId: z.string().uuid().optional(),
      },
      annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: false },
    },
    tool(async (args) => {
      const tour = await api.get<Tour>(`/tours/${args.tourId}`);
      const result = await api.post<CampaignStatus>('/campaigns', {
        title: tour.title, destination: tour.destination, durationDays: tour.durationDays, priceFrom: tour.priceFrom,
        currency: tour.currency, priceBasis: tour.priceBasis, itinerary: tour.itinerary, highlights: tour.highlights,
        targetAudience: tour.targetAudience, tourId: tour.id, saveAsTour: false,
        sourcingMode: args.media === 'my-media' ? 'UserOnly' : args.media === 'stock' ? 'StockOnly' : 'HybridBlend',
        pinnedMediaAssetIds: args.mediaAssetIds ?? [], sourceFolderId: args.libraryFolderId,
        formats: args.formats, reelStyle: args.reelStyle, musicMode: args.music, musicTrackId: args.musicTrackId,
      });
      return json({ campaignId: result.id, status: result.status, next: 'Call wait_for_drafts with this campaignId (AI drafts take a few minutes).' });
    }),
  );

  server.registerTool(
    'request_changes',
    {
      title: 'Ask for changes',
      description: 'Asks TravelPromo\'s AI for a new round of drafts with your notes (e.g. "shorter hooks, mention the lake"). Drafts you wrote yourself are rewritten by the AI; to keep your own words, make new drafts with create_posts_from_copy instead.',
      inputSchema: { campaignId: z.string().uuid(), notes: z.string().min(3).max(2000) },
      annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: false },
    },
    tool(async ({ campaignId, notes }) => json(await api.post<CampaignStatus>(`/campaigns/${campaignId}/revisions`, { notes }))),
  );
}

server.registerTool(
  'wait_for_drafts',
  {
    title: 'Wait for drafts',
    description: 'Waits until a round of drafts has finished (or failed) and lists them with preview links. If it is still working when the wait ends, call it again.',
    inputSchema: { campaignId: z.string().uuid(), maxWaitSeconds: z.number().int().min(5).max(600).default(120) },
    annotations: readOnly,
  },
  tool(async ({ campaignId, maxWaitSeconds }) => {
    const deadline = Date.now() + maxWaitSeconds * 1000;
    let campaign = await api.get<Campaign>(`/campaigns/${campaignId}`);
    while ((campaign.status === 'Generating' || campaign.status === 'Revising') && Date.now() < deadline) {
      await new Promise((r) => setTimeout(r, 5000));
      campaign = await api.get<Campaign>(`/campaigns/${campaignId}`);
    }
    const done = !(campaign.status === 'Generating' || campaign.status === 'Revising');
    return json({
      campaignId,
      status: campaign.status,
      finished: done,
      problem: campaign.lastError ?? undefined,
      drafts: campaign.posts.map(postSummary),
      next: done
        ? campaign.status === 'Failed'
          ? 'Something went wrong; read "problem". Fix it and make the drafts again.'
          : 'Look at them with view_post. They are in the studio for the team to review.'
        : `Still working (${campaign.posts.length} ready so far). Call wait_for_drafts again.`,
    });
  }),
);

server.registerTool(
  'list_posts',
  {
    title: 'List posts',
    description: 'Drafts and saved posts, newest first.',
    inputSchema: {
      status: z.enum(['Draft', 'Saved']).optional(),
      format: z.enum(['Reel', 'ImagePost', 'Carousel', 'Story']).optional(),
      campaignId: z.string().uuid().optional(),
      limit: z.number().int().min(1).max(100).default(30),
    },
    annotations: readOnly,
  },
  tool(async ({ status, format, campaignId, limit }) => {
    const posts = await api.get<Post[]>('/posts', { status, format, campaignId });
    return json({ count: posts.length, posts: posts.slice(0, limit).map(postSummary) });
  }),
);

server.registerTool(
  'view_post',
  {
    title: 'Look at a post',
    description: 'Shows you a draft or saved post as it will appear: the image, the carousel cards (up to 6) or the Reel\'s cover frame, with its text.',
    inputSchema: { postId: z.string().uuid(), maxSize: z.number().int().min(256).max(1568).default(900) },
    annotations: readOnly,
  },
  tool(async ({ postId, maxSize }) => {
    const post = await api.get<Post>(`/posts/${postId}`);
    const images = post.assets.filter((a) => a.role !== 'Video').sort((a, b) => a.order - b.order).slice(0, 6);
    const pictures = await Promise.all(images.map((a) => remotePicture(a.url, maxSize)));
    return {
      content: [
        ...pictures.map((p) => ({ type: 'image' as const, data: p.data, mimeType: p.mimeType })),
        { type: 'text', text: JSON.stringify(postSummary(post), null, 1) },
      ],
    };
  }),
);

if (canDraft) {
  server.registerTool(
    'update_post_text',
    {
      title: 'Edit a post\'s caption',
      description: 'Changes a post\'s caption and hashtags (the words on the picture stay as rendered; to change those, make new drafts).',
      inputSchema: { postId: z.string().uuid(), caption: z.string().max(2200), hashtags: z.array(z.string()).max(30).default([]) },
      annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: true, openWorldHint: false },
    },
    tool(async ({ postId, caption, hashtags }) => json(postSummary(await api.put<Post>(`/posts/${postId}`, { caption, hashtags })))),
  );

  server.registerTool(
    'save_posts',
    {
      title: 'Save posts to the library',
      description: 'Keeps drafts in the agency\'s post library (nothing is posted).',
      inputSchema: { postIds: z.array(z.string().uuid()).min(1).max(50) },
      annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: true, openWorldHint: false },
    },
    tool(async ({ postIds }) => json(await api.post('/posts/save', { postIds }))),
  );
}

// ── Scheduling and publishing (only when the key allows it) ───────────────────

if (canSchedule || canPublish) {
  server.registerTool(
    'list_social_pages',
    {
      title: 'List Facebook pages',
      description: 'The Facebook pages (and their Instagram accounts) TravelPromo can post to.',
      inputSchema: {},
      annotations: readOnly,
    },
    tool(async () => json((await api.get<MetaAccount[]>('/meta-accounts')).filter((m) => !m.revokedAt).map((m) => ({ id: m.id, page: m.pageName, instagram: Boolean(m.instagramBusinessAccountId) })))),
  );

  const publishInput = {
    postId: z.string().uuid(),
    pageId: z.string().uuid().describe('From list_social_pages'),
    facebook: z.boolean().default(true),
    instagram: z.boolean().default(true),
    caption: z.string().max(2200).optional().describe('Replaces the saved caption for this post only'),
    confirm: z.literal(true).describe('Set to true only after the user confirmed the page, platforms, time and caption'),
  };

  server.registerTool(
    'schedule_post',
    {
      title: 'Schedule a post',
      description: 'Puts a post on the calendar for Facebook and/or Instagram at a time in the agency\'s time zone. Only when the user asked for it and confirmed the details. Paid ads are not possible here.',
      inputSchema: { ...publishInput, at: z.string().regex(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/).describe('Local time, e.g. 2026-12-01T09:30') },
      annotations: { readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: true },
    },
    tool(async ({ postId, pageId, facebook, instagram, caption, at }) =>
      json(await api.post(`/posts/${postId}/publications`, { metaAccountId: pageId, publishToFacebook: facebook, publishToInstagram: instagram, captionOverride: caption, scheduledForLocal: at })),
    ),
  );

  if (canPublish) {
    server.registerTool(
      'publish_post_now',
      {
        title: 'Publish a post now',
        description: 'Posts to Facebook and/or Instagram right away; the public sees it at once. Only when the user explicitly asked to publish now and confirmed the page, platforms and caption.',
        inputSchema: publishInput,
        annotations: { readOnlyHint: false, destructiveHint: true, idempotentHint: false, openWorldHint: true },
      },
      tool(async ({ postId, pageId, facebook, instagram, caption }) =>
        json(await api.post(`/posts/${postId}/publications`, { metaAccountId: pageId, publishToFacebook: facebook, publishToInstagram: instagram, captionOverride: caption })),
      ),
    );
  }
}

await server.connect(new StdioServerTransport());
log(`Ready (${api.address}; shared folders: ${folders.roots.length ? folders.roots.join(', ') : 'none'}).`);
