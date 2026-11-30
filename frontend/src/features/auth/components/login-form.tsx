'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import Link from 'next/link';
import { useSearchParams } from 'next/navigation';
import { useForm } from 'react-hook-form';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Field, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { errorMessage, navigateAfterSessionChange } from '@/lib/api-client';
import { useLogin } from '../api';
import { loginSchema, type LoginValues } from '../schemas';
import { AuthCard } from './auth-card';

/** Only same-site relative paths, so ?next= can't redirect off-site. */
const safeNext = (next: string | null) => (next?.startsWith('/') && !next.startsWith('//') ? next : '/calendar');

// Messages for the no-JavaScript fallback (the route handler redirects back with ?error=).
const FALLBACK_ERRORS: Record<string, string> = {
  credentials: 'Invalid email or password.',
  invalid: 'Please check your details and try again.',
  unavailable: 'The service is not responding. Please try again shortly.',
};

export function LoginForm({ signUpOpen = true }: { signUpOpen?: boolean }) {
  const searchParams = useSearchParams();
  const next = safeNext(searchParams.get('next'));
  const fallbackError = FALLBACK_ERRORS[searchParams.get('error') ?? ''];
  const login = useLogin();
  const form = useForm<LoginValues>({ resolver: zodResolver(loginSchema), defaultValues: { email: '', password: '' } });
  const { errors } = form.formState;

  const onSubmit = form.handleSubmit((values) =>
    login.mutate(values, { onSuccess: () => navigateAfterSessionChange(next) }),
  );

  return (
    <AuthCard title="Sign in" description="Review and publish your agency's promo videos.">
      {/* method/action make a submit before hydration a POST to the route handler —
          never a GET that would put the password in the URL. Once hydrated, onSubmit takes over. */}
      <form method="post" action="/api/auth/login" onSubmit={onSubmit} noValidate>
        <input type="hidden" name="next" value={next} />
        <FieldGroup>
          {(login.isError || (fallbackError && login.isIdle)) && (
            <Alert variant="destructive">
              <AlertDescription>{login.isError ? errorMessage(login.error) : fallbackError}</AlertDescription>
            </Alert>
          )}
          <Field data-invalid={!!errors.email}>
            <FieldLabel htmlFor="email">Email</FieldLabel>
            <Input id="email" type="email" autoComplete="email" aria-invalid={!!errors.email} {...form.register('email')} />
            <FieldError errors={[errors.email]} />
          </Field>
          <Field data-invalid={!!errors.password}>
            <FieldLabel htmlFor="password">Password</FieldLabel>
            <Input
              id="password"
              type="password"
              autoComplete="current-password"
              aria-invalid={!!errors.password}
              {...form.register('password')}
            />
            <FieldError errors={[errors.password]} />
          </Field>
          <Button type="submit" disabled={login.isPending}>
            {login.isPending ? 'Signing in…' : 'Sign in'}
          </Button>
          {signUpOpen ? (
            <p className="text-center text-sm text-muted-foreground">
              New agency?{' '}
              <Link href="/register" className="font-medium text-foreground underline-offset-4 hover:underline">
                Create an account
              </Link>
            </p>
          ) : (
            <p className="text-center text-sm text-muted-foreground">Accounts are by invitation. Ask your agency&rsquo;s owner to invite you.</p>
          )}
        </FieldGroup>
      </form>
    </AuthCard>
  );
}
