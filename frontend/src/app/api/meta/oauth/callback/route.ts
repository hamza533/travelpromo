import { BACKEND_URL, getAccessToken } from '@/lib/server/session';

// Facebook Login redirects the browser here (register exactly this URL in the Meta app as a
// "Valid OAuth Redirect URI"). The session cookie identifies the user, so the code is handed to
// the API with their token; the API checks the signed state and exchanges the code.

// Relative Location: request.url carries the container's bind address.
const back = (query: string) => new Response(null, { status: 303, headers: { Location: `/integrations?${query}` } });

export async function GET(request: Request) {
  const params = new URL(request.url).searchParams;
  const code = params.get('code');
  const state = params.get('state');

  // The user cancelled or Facebook refused.
  if (!code || !state) {
    // Facebook's own error text is technical; the user only needs to know it didn't finish.
    const cancelled = params.get('error_reason') === 'user_denied' || params.get('error') === 'access_denied';
    const reason = cancelled ? 'Facebook sign-in was cancelled.' : 'Facebook didn’t finish connecting. Please try again.';
    return back(`metaError=${encodeURIComponent(reason)}`);
  }

  const token = await getAccessToken();
  if (!token) return new Response(null, { status: 303, headers: { Location: '/login?next=%2Fintegrations' } });

  try {
    const response = await fetch(`${BACKEND_URL}/api/meta-accounts/login/complete`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ code, state }),
      cache: 'no-store',
    });
    const body = await response.json().catch(() => null);
    if (!response.ok) {
      const detail = (body as { detail?: string } | null)?.detail ?? 'Facebook sign-in failed.';
      return back(`metaError=${encodeURIComponent(detail.slice(0, 300))}`);
    }
    return back(`connect=${encodeURIComponent((body as { sessionId: string }).sessionId)}`);
  } catch {
    return back(`metaError=${encodeURIComponent('We can’t reach the service right now. Please try again in a moment.')}`);
  }
}
