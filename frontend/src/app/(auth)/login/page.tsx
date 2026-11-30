import type { Metadata } from 'next';
import { Suspense } from 'react';
import { LoginForm } from '@/features/auth/components/login-form';
import { signUpOpen } from '@/lib/server/signup';

export const metadata: Metadata = { title: 'Sign in' };

export default function LoginPage() {
  // LoginForm reads ?next= (request data), so it renders behind a Suspense boundary.
  return (
    <Suspense>
      <LoginForm signUpOpen={signUpOpen()} />
    </Suspense>
  );
}
