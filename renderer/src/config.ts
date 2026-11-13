const port = Number(process.env.PORT ?? 3100);

export const config = {
  port,
  /** Base URL the headless Chrome inside this container uses for our own assets (music). */
  internalBaseUrl: `http://localhost:${port}`,
  compositionEntry: process.env.COMPOSITION_ENTRY ?? '/app/composition/index.ts',
  /**
   * Root of the media volume shared with the API. Renders go to renders/{agency}/… below it; the
   * API records them as MediaFiles (quota) and serves them at {BACKEND_PUBLIC_URL}/media/….
   */
  mediaRoot: process.env.MEDIA_ROOT ?? '/data/media',
  /** Renders made before media storage existed; still served at /media/* so old posts keep playing. */
  legacyRendersDir: process.env.LEGACY_RENDERS_DIR ?? '/data/renders',
  audioDir: process.env.AUDIO_DIR ?? '/app/audio',
  /** Remotion's frame concurrency; null lets Remotion pick based on CPU count. */
  concurrency: process.env.RENDER_CONCURRENCY ? Number(process.env.RENDER_CONCURRENCY) : null,
  /** Remotion Company License key, if your organisation needs one (see README). */
  licenseKey: process.env.REMOTION_LICENSE_KEY || null,
  /**
   * Agency media (e.g. uploaded logos) is served by the API under its public URL, which isn't
   * reachable from inside this container in local dev (localhost:5000 is the renderer itself).
   * Props pointing at the public URL are rewritten to the internal one before rendering.
   */
  backendPublicUrl: (process.env.BACKEND_PUBLIC_URL ?? '').replace(/\/$/, ''),
  backendInternalUrl: (process.env.BACKEND_INTERNAL_URL ?? '').replace(/\/$/, ''),
};
