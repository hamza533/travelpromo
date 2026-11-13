'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import Link from 'next/link';
import { useForm } from 'react-hook-form';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { applyFieldErrors, errorMessage, navigateAfterSessionChange } from '@/lib/api-client';
import { useRegister } from '../api';
import { registerSchema, type RegisterValues } from '../schemas';
import { AuthCard } from './auth-card';

const FIELDS = ['agencyName', 'fullName', 'email', 'password'] as const;

export function RegisterForm() {
  const register = useRegister();
  const form = useForm<RegisterValues>({
    resolver: zodResolver(registerSchema),
    defaultValues: { agencyName: '', fullName: '', email: '', password: '' },
  });
  const { errors } = form.formState;

  const onSubmit = form.handleSubmit((values) =>
    register.mutate(values, {
      onSuccess: () => navigateAfterSessionChange('/brand-kit'),
      onError: (error) => applyFieldErrors(error, form.setError, FIELDS),
    }),
  );

  const text = (name: (typeof FIELDS)[number], label: string, type = 'text', autoComplete?: string, hint?: string) => (
    <Field data-invalid={!!errors[name]}>
      <FieldLabel htmlFor={name}>{label}</FieldLabel>
      <Input id={name} type={type} autoComplete={autoComplete} aria-invalid={!!errors[name]} {...form.register(name)} />
      {hint && <FieldDescription>{hint}</FieldDescription>}
      <FieldError errors={[errors[name]]} />
    </Field>
  );

  return (
    <AuthCard title="Create your agency account" description="Set up your brand once; every video uses it.">
      {/* A submit before hydration must POST (never GET the password into the URL). */}
      <form method="post" action="/api/auth/register" onSubmit={onSubmit} noValidate>
        <FieldGroup>
          {register.isError && Object.keys(errors).length === 0 && (
            <Alert variant="destructive">
              <AlertDescription>{errorMessage(register.error)}</AlertDescription>
            </Alert>
          )}
          {text('agencyName', 'Agency name', 'text', 'organization')}
          {text('fullName', 'Your name', 'text', 'name')}
          {text('email', 'Email', 'email', 'email')}
          {text('password', 'Password', 'password', 'new-password', 'At least 8 characters with upper- and lowercase letters and a number.')}
          <Button type="submit" disabled={register.isPending}>
            {register.isPending ? 'Creating account…' : 'Create account'}
          </Button>
          <p className="text-center text-sm text-muted-foreground">
            Already registered?{' '}
            <Link href="/login" className="font-medium text-foreground underline-offset-4 hover:underline">
              Sign in
            </Link>
          </p>
        </FieldGroup>
      </form>
    </AuthCard>
  );
}
