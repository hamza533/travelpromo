'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { KeyRound, Save } from 'lucide-react';
import { useEffect } from 'react';
import { useForm } from 'react-hook-form';
import { toast } from 'sonner';
import { z } from 'zod';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { useAccount, useChangePassword, useUpdateAccount } from '../api';

const nameSchema = z.object({ fullName: z.string().trim().min(1, 'Enter your name.').max(200) });

const passwordSchema = z
  .object({
    currentPassword: z.string().min(1, 'Enter your current password.'),
    newPassword: z
      .string()
      .min(8, 'Use at least 8 characters.')
      .regex(/[a-z]/, 'Include a lowercase letter.')
      .regex(/[A-Z]/, 'Include an uppercase letter.')
      .regex(/\d/, 'Include a number.'),
    confirmPassword: z.string(),
  })
  .refine((v) => v.newPassword === v.confirmPassword, { path: ['confirmPassword'], message: 'The passwords don’t match.' });

export function AccountSettings() {
  const account = useAccount();
  if (account.isPending) return <Skeleton className="h-96 w-full" />;

  return (
    <div className="space-y-6">
      <ProfileCard email={account.data?.email ?? ''} fullName={account.data?.fullName ?? ''} />
      <PasswordCard />
    </div>
  );
}

function ProfileCard({ email, fullName }: { email: string; fullName: string }) {
  const update = useUpdateAccount();
  const form = useForm<z.infer<typeof nameSchema>>({ resolver: zodResolver(nameSchema), defaultValues: { fullName } });
  const error = form.formState.errors.fullName;

  useEffect(() => form.reset({ fullName }), [fullName, form]);

  const onSubmit = form.handleSubmit((values) =>
    update.mutate(values, {
      onSuccess: () => toast.success('Name updated.'),
      onError: (e) => {
        if (!applyFieldErrors(e, form.setError, ['fullName'] as const)) toast.error(errorMessage(e));
      },
    }),
  );

  return (
    <form onSubmit={onSubmit} noValidate>
      <Card>
        <CardHeader>
          <CardTitle>Your profile</CardTitle>
          <CardDescription>Signed in as {email}.</CardDescription>
        </CardHeader>
        <CardContent>
          <FieldGroup>
            <Field data-invalid={!!error}>
              <FieldLabel htmlFor="fullName">Full name</FieldLabel>
              <Input id="fullName" autoComplete="name" aria-invalid={!!error} {...form.register('fullName')} />
              <FieldError errors={[error]} />
            </Field>
            <Button type="submit" className="w-fit" disabled={update.isPending || !form.formState.isDirty}>
              <Save className="size-4" /> {update.isPending ? 'Saving…' : 'Save'}
            </Button>
          </FieldGroup>
        </CardContent>
      </Card>
    </form>
  );
}

function PasswordCard() {
  const change = useChangePassword();
  const form = useForm<z.infer<typeof passwordSchema>>({
    resolver: zodResolver(passwordSchema),
    defaultValues: { currentPassword: '', newPassword: '', confirmPassword: '' },
  });
  const { errors } = form.formState;

  const onSubmit = form.handleSubmit(({ currentPassword, newPassword }) =>
    change.mutate(
      { currentPassword, newPassword },
      {
        onSuccess: () => {
          form.reset();
          toast.success('Password changed.');
        },
        onError: (e) => {
          if (!applyFieldErrors(e, form.setError, ['currentPassword', 'newPassword'] as const)) toast.error(errorMessage(e));
        },
      },
    ),
  );

  const password = (name: 'currentPassword' | 'newPassword' | 'confirmPassword', label: string, autoComplete: string, hint?: string) => (
    <Field data-invalid={!!errors[name]}>
      <FieldLabel htmlFor={name}>{label}</FieldLabel>
      <Input id={name} type="password" autoComplete={autoComplete} aria-invalid={!!errors[name]} {...form.register(name)} />
      {hint && <FieldDescription>{hint}</FieldDescription>}
      <FieldError errors={[errors[name]]} />
    </Field>
  );

  return (
    // method="post": a submit before hydration must never put passwords in the URL.
    <form method="post" onSubmit={onSubmit} noValidate>
      <Card>
        <CardHeader>
          <CardTitle>Password</CardTitle>
          <CardDescription>Use a password you don’t use anywhere else.</CardDescription>
        </CardHeader>
        <CardContent>
          <FieldGroup>
            {password('currentPassword', 'Current password', 'current-password')}
            <div className="grid gap-4 sm:grid-cols-2">
              {password('newPassword', 'New password', 'new-password', 'At least 8 characters with upper- and lowercase letters and a number.')}
              {password('confirmPassword', 'Confirm new password', 'new-password')}
            </div>
            <Button type="submit" variant="outline" className="w-fit" disabled={change.isPending}>
              <KeyRound className="size-4" /> {change.isPending ? 'Changing…' : 'Change password'}
            </Button>
          </FieldGroup>
        </CardContent>
      </Card>
    </form>
  );
}
