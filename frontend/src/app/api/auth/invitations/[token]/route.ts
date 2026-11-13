import { BACKEND_URL, problem } from '@/lib/server/session';

/** Public preview of an invitation (agency, role, who invited) for the accept page. */
export async function GET(_request: Request, ctx: RouteContext<'/api/auth/invitations/[token]'>) {
  const { token } = await ctx.params;
  try {
    const response = await fetch(`${BACKEND_URL}/api/auth/invitations/${encodeURIComponent(token)}`, { cache: 'no-store' });
    return new Response(await response.text(), {
      status: response.status,
      headers: { 'Content-Type': response.headers.get('content-type') ?? 'application/json' },
    });
  } catch {
    return problem(502, 'Service unavailable', 'We can’t reach the service right now. Please try again in a moment.');
  }
}
