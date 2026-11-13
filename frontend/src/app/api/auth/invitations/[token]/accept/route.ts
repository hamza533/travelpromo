import { acceptInvitation, exchangeCredentials } from '@/lib/server/auth-exchange';

/** Accepts an invitation and signs the new member in (session cookie set like login). */
export async function POST(request: Request, ctx: RouteContext<'/api/auth/invitations/[token]/accept'>) {
  const { token } = await ctx.params;
  return exchangeCredentials(request, acceptInvitation(token));
}
