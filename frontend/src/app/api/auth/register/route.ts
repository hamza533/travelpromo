import { exchangeCredentials, REGISTER } from '@/lib/server/auth-exchange';

export async function POST(request: Request) {
  return exchangeCredentials(request, REGISTER);
}
