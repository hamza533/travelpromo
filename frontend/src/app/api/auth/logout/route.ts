import { clearSession } from '@/lib/server/session';

export async function POST() {
  await clearSession();
  return new Response(null, { status: 204 });
}
