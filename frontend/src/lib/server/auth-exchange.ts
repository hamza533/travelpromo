import { BACKEND_URL, problem, setSession, type AuthResponse } from './session';

type Flow = { apiPath: string; formPage: string; fields: readonly string[]; successPath: string };

/** Joining a team through an invitation link (the token is the credential). */
export const acceptInvitation = (token: string): Flow => ({
  apiPath: `/api/auth/invitations/${encodeURIComponent(token)}/accept`,
  formPage: `/invite/${encodeURIComponent(token)}`,
  fields: ['fullName', 'password'],
  successPath: '/calendar',
});

export const LOGIN: Flow = { apiPath: '/api/auth/login', formPage: '/login', fields: ['email', 'password'], successPath: '/calendar' };
export const REGISTER: Flow = {
  apiPath: '/api/auth/register',
  formPage: '/register',
  fields: ['agencyName', 'fullName', 'email', 'password'],
  successPath: '/settings/brand',
};

/** Only same-site relative paths, so `next` can't redirect off-site. */
const safeNext = (next: FormDataEntryValue | null, fallback: string) =>
  typeof next === 'string' && next.startsWith('/') && !next.startsWith('//') ? next : fallback;

/**
 * Forwards a login/register request to the API. On success the token is stored in httpOnly
 * cookies and only the user profile is returned to the browser; errors (ProblemDetails) pass through.
 *
 * Two request shapes are accepted:
 * - JSON from the hydrated React form (responds with JSON);
 * - a native form POST, if the user submits before JavaScript has loaded (responds with a
 *   303 redirect). The forms declare method="post" so credentials never end up in a URL.
 */
export async function exchangeCredentials(request: Request, flow: Flow) {
  const isNativeForm = (request.headers.get('content-type') ?? '').includes('application/x-www-form-urlencoded');
  const form = isNativeForm ? await request.formData() : null;
  const body = form ? JSON.stringify(Object.fromEntries(flow.fields.map((f) => [f, String(form.get(f) ?? '')]))) : await request.text();

  let response: Response;
  try {
    response = await fetch(`${BACKEND_URL}${flow.apiPath}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body,
      cache: 'no-store',
    });
  } catch {
    return form ? redirect(request, `${flow.formPage}?error=unavailable`) : problem(502, 'Service unavailable', 'We can’t reach the service right now. Please try again in a moment.');
  }

  if (!response.ok) {
    if (form) return redirect(request, `${flow.formPage}?error=${response.status === 401 ? 'credentials' : 'invalid'}`);
    return new Response(await response.text(), {
      status: response.status,
      headers: { 'Content-Type': response.headers.get('content-type') ?? 'application/problem+json' },
    });
  }

  const user = await setSession((await response.json()) as AuthResponse);
  return form ? redirect(request, safeNext(form.get('next'), flow.successPath)) : Response.json(user);
}

// 303 so the browser follows with a GET (and never re-posts the credentials). The Location is
// relative on purpose: request.url carries the bind address (0.0.0.0) inside the container.
const redirect = (_request: Request, path: string) => new Response(null, { status: 303, headers: { Location: path } });
