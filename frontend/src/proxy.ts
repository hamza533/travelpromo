import { NextResponse, type NextRequest } from 'next/server';

// Route guard: pages need a session cookie; /login and /register bounce signed-in users.
// It only checks presence — the API validates the token, and an expired one clears the
// cookie via /api/backend (see that route), which sends the user back here.

const TOKEN_COOKIE = 'travelapp_token';
const PUBLIC_PAGES = new Set(['/login', '/register']);
const OPEN_PREFIXES = ['/invite/', '/meta/deletion'];

export function proxy(request: NextRequest) {
  const { pathname, search } = request.nextUrl;
  const signedIn = request.cookies.has(TOKEN_COOKIE);

  if (PUBLIC_PAGES.has(pathname)) {
    return signedIn ? NextResponse.redirect(new URL('/calendar', request.url)) : NextResponse.next();
  }
  // Open to everyone, signed in or not: invitation links and Meta's data-deletion status page.
  if (OPEN_PREFIXES.some((prefix) => pathname.startsWith(prefix))) return NextResponse.next();

  if (!signedIn) {
    const login = new URL('/login', request.url);
    if (pathname !== '/') login.searchParams.set('next', `${pathname}${search}`);
    return NextResponse.redirect(login);
  }

  return NextResponse.next();
}

export const config = {
  // Everything except API routes (they authenticate themselves) and static assets.
  matcher: ['/((?!api|_next/static|_next/image|favicon.ico|.*\\..*).*)'],
};
