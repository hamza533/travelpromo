import { getAccessToken, getSessionUser, problem } from '@/lib/server/session';

/** The signed-in user's profile (never the token). */
export async function GET() {
  const user = (await getAccessToken()) ? await getSessionUser() : null;
  return user ? Response.json(user) : problem(401, 'Unauthorized');
}
