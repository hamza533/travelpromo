import { BACKEND_URL, clearSession, getAccessToken, problem } from '@/lib/server/session';

// Backend-for-frontend proxy: /api/backend/<path> → API /api/<path>, with the JWT from the
// httpOnly cookie as a Bearer token. Same-origin for the browser, so no CORS and no token in JS.

// Auth has its own handlers (they set cookies); webhooks are server-to-server only.
const BLOCKED_PREFIXES = new Set(['auth', 'webhooks']);

async function forward(request: Request, ctx: RouteContext<'/api/backend/[...path]'>) {
  const { path } = await ctx.params;
  if (BLOCKED_PREFIXES.has(path[0])) return problem(404, 'Not found', 'We couldn’t find what you were looking for.');

  const token = await getAccessToken();
  if (!token) return problem(401, 'Unauthorized', 'Please sign in again.');

  const search = new URL(request.url).search;
  const target = `${BACKEND_URL}/api/${path.map(encodeURIComponent).join('/')}${search}`;
  const hasBody = request.method !== 'GET' && request.method !== 'HEAD';

  let response: Response;
  try {
    const length = request.headers.get('content-length');
    response = await fetch(target, {
      method: request.method,
      headers: {
        Authorization: `Bearer ${token}`,
        Accept: 'application/json',
        ...(hasBody ? { 'Content-Type': request.headers.get('content-type') ?? 'application/json' } : {}),
        // Lets the API reject an oversized upload before reading it.
        ...(hasBody && length ? { 'Content-Length': length } : {}),
      },
      // Streamed byte-for-byte: media uploads can be hundreds of MB, so never buffer them here.
      body: hasBody ? request.body : undefined,
      // Required by Node's fetch for a streaming request body.
      duplex: 'half',
      cache: 'no-store',
    } as RequestInit & { duplex: 'half' });
  } catch {
    return problem(502, 'Service unavailable', 'We can’t reach the service right now. Please try again in a moment.');
  }

  // Expired/invalid token: drop the session so the next navigation goes to /login.
  if (response.status === 401) await clearSession();

  const body = response.status === 204 ? null : await response.text();
  return new Response(body || null, {
    status: response.status,
    headers: { 'Content-Type': response.headers.get('content-type') ?? 'application/json' },
  });
}

export { forward as GET, forward as POST, forward as PUT, forward as PATCH, forward as DELETE };
