'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { useMutation, useQuery } from '@tanstack/react-query';
import { PartyPopper } from 'lucide-react';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { applyFieldErrors, authApi, errorMessage, navigateAfterSessionChange } from '@/lib/api-client';
import { AuthCard } from '@/features/auth/components/auth-card';
import { ROLE_INFO, type TeamRole } from '../api';
import { RoleBadge } from './team-settings';

type Preview = { agencyName: string; email: string; role: TeamRole; invitedBy: string; expiresAt: string; isValid: boolean; problem: string | null };

const schema = z.object({
  fullName: z.string().trim().min(1, 'Enter your name.').max(200),
  password: z.string().min(8, 'At least 8 characters.'),
});
type Values = z.infer<typeof schema>;

/** Public page behind an invitation link: shows who invited you to what, then sets your name and password. */
export function AcceptInvite() {
  const { token } = useParams<{ token: string }>();
  const preview = useQuery({ queryKey: ['invitation', token], queryFn: () => authApi<Preview>(`/invitations/${encodeURIComponent(token)}`), retry: false });
  const accept = useMutation({
    mutationFn: (values: Values) => authApi(`/invitations/${encodeURIComponent(token)}/accept`, { method: 'POST', body: values }),
  });
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { fullName: '', password: '' } });
  const { errors } = form.formState;

  const onSubmit = form.handleSubmit((values) =>
    accept.mutate(values, {
      onSuccess: () => navigateAfterSessionChange('/calendar'),
      onError: (error) => applyFieldErrors(error, form.setError, ['fullName', 'password'] as const),
    }),
  );

  if (preview.isPending) {
    return (
      <AuthCard title="Join your team" description="Checking your invitation…">
        <Skeleton className="h-40 w-full" />
      </AuthCard>
    );
  }

  if (preview.isError || !preview.data.isValid) {
    return (
      <AuthCard title="This invitation can't be used" description="Invitation links are single-use and valid for 7 days.">
        <Alert variant="destructive">
          <AlertDescription>{preview.data?.problem ?? 'This invitation link is invalid. Ask for a new one.'}</AlertDescription>
        </Alert>
        <p className="mt-4 text-center text-sm text-muted-foreground">
          Already have an account?{' '}
          <Link href="/login" className="font-medium text-foreground underline-offset-4 hover:underline">
            Sign in
          </Link>
        </p>
      </AuthCard>
    );
  }

  const p = preview.data;
  return (
    <AuthCard title={`Join ${p.agencyName}`} description={`${p.invitedBy} invited ${p.email}.`}>
      <div className="mb-5 flex items-center gap-3 rounded-xl bg-orange-50 p-3 dark:bg-orange-400/10">
        <PartyPopper className="size-5 shrink-0 text-orange-500" aria-hidden="true" />
        <div className="space-y-1 text-sm">
          <RoleBadge role={p.role} />
          <p className="text-muted-foreground">{ROLE_INFO[p.role].description}.</p>
        </div>
      </div>
      {/* A submit before hydration must POST (never GET the password into the URL). */}
      <form method="post" action={`/api/auth/invitations/${encodeURIComponent(token)}/accept`} onSubmit={onSubmit} noValidate>
        <FieldGroup>
          {accept.isError && Object.keys(errors).length === 0 && (
            <Alert variant="destructive">
              <AlertDescription>{errorMessage(accept.error)}</AlertDescription>
            </Alert>
          )}
          <Field>
            <FieldLabel htmlFor="invite-email-readonly">Email</FieldLabel>
            <Input id="invite-email-readonly" value={p.email} readOnly className="bg-muted/50" autoComplete="username" />
          </Field>
          <Field data-invalid={!!errors.fullName}>
            <FieldLabel htmlFor="fullName">Your name</FieldLabel>
            <Input id="fullName" autoComplete="name" aria-invalid={!!errors.fullName} {...form.register('fullName')} />
            <FieldError errors={[errors.fullName]} />
          </Field>
          <Field data-invalid={!!errors.password}>
            <FieldLabel htmlFor="password">Choose a password</FieldLabel>
            <Input id="password" type="password" autoComplete="new-password" aria-invalid={!!errors.password} {...form.register('password')} />
            <FieldDescription>At least 8 characters with upper- and lowercase letters and a number.</FieldDescription>
            <FieldError errors={[errors.password]} />
          </Field>
          <Button type="submit" className="bg-orange-500 text-white hover:bg-orange-600" disabled={accept.isPending}>
            {accept.isPending ? 'Joining…' : `Join ${p.agencyName}`}
          </Button>
        </FieldGroup>
      </form>
    </AuthCard>
  );
}
