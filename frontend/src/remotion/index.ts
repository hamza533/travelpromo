// Remotion entry point. This folder is shared: the Next.js app imports TourPromo for
// @remotion/player previews, and the renderer container mounts it read-only at
// /app/composition and bundles this file for server-side MP4 renders. Keep imports relative
// (no "@/" alias) so both bundlers resolve them.
import { registerRoot } from 'remotion';
import { RemotionRoot } from './Root';

registerRoot(RemotionRoot);
