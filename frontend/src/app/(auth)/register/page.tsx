import type { Metadata } from 'next';
import Link from 'next/link';
import { AuthCard } from '@/features/auth/components/auth-card';
import { RegisterForm } from '@/features/auth/components/register-form';
import { signUpOpen } from '@/lib/server/signup';

export const metadata: Metadata = { title: 'Create account' };

export default function RegisterPage() {
  if (!signUpOpen()) {
    return (
      <AuthCard title="Accounts are by invitation" description="Ask your agency's owner to invite you from Settings → Team.">
        <p className="text-center text-sm text-muted-foreground">
          Already have an account?{' '}
          <Link href="/login" className="font-medium text-foreground underline-offset-4 hover:underline">
            Sign in
          </Link>
        </p>
      </AuthCard>
    );
  }
  return <RegisterForm />;
}
