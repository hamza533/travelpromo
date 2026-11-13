import { exchangeCredentials, LOGIN } from '@/lib/server/auth-exchange';

export async function POST(request: Request) {
  return exchangeCredentials(request, LOGIN);
}
