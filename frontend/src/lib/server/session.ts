// Server-only session helpers for route handlers. The JWT lives in an httpOnly cookie, so
// browser JavaScript can never read it; /api/backend/* attaches it to requests to the API.
import { cookies } from 'next/headers';

export const TOKEN_COOKIE = 'travelapp_token';
const USER_COOKIE = 'travelapp_user';

export const BACKEND_URL = process.env.API_INTERNAL_BASE_URL ?? 'http://backend:5000';

/** Shape of the API's AuthResponse. */
export type AuthResponse = {
  accessToken: string;
  expiresAt: string;
  userId: string;
  agencyId: string;
  email: string;
  fullName: string;
};

export type SessionUser = Omit<AuthResponse, 'accessToken'>;

export async function setSession(auth: AuthResponse): Promise<SessionUser> {
  const { accessToken, ...user } = auth;
  const store = await cookies();
  const options = {
    httpOnly: true,
    sameSite: 'lax' as const,
    secure: process.env.NODE_ENV === 'production',
    path: '/',
    expires: new Date(auth.expiresAt),
  };
  store.set(TOKEN_COOKIE, accessToken, options);
  store.set(USER_COOKIE, JSON.stringify(user), options);
  return user;
}

export async function clearSession(): Promise<void> {
  const store = await cookies();
  store.delete(TOKEN_COOKIE);
  store.delete(USER_COOKIE);
}

export async function getAccessToken(): Promise<string | undefined> {
  return (await cookies()).get(TOKEN_COOKIE)?.value;
}

export async function getSessionUser(): Promise<SessionUser | null> {
  const raw = (await cookies()).get(USER_COOKIE)?.value;
  if (!raw) return null;
  try {
    return JSON.parse(raw) as SessionUser;
  } catch {
    return null;
  }
}

export const problem = (status: number, title: string, detail?: string) =>
  Response.json({ status, title, detail }, { status, headers: { 'Content-Type': 'application/problem+json' } });
