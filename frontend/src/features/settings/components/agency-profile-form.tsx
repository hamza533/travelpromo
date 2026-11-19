'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { Save } from 'lucide-react';
import { useEffect } from 'react';
import { useForm } from 'react-hook-form';
import { toast } from 'sonner';
import { z } from 'zod';
import { NativeSelect } from '@/components/native-select';
import { StorageMeter } from '@/components/storage-meter';
import { countryOptions } from '@/features/whatsapp/countries';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { useSettings, useUpdateProfile, type AgencyProfile } from '../api';

const phone = z.string().trim().regex(/^(\+?[0-9 ()-]{6,40})?$/, 'Use digits, spaces, (), - and an optional leading +.');

const schema = z.object({
  name: z.string().trim().min(1, 'Your agency needs a name.').max(200),
  tagline: z.string().trim().max(150),
  contactPhone: phone,
  whatsAppNumber: phone,
  website: z.string().trim().max(200),
  email: z.union([z.literal(''), z.email('Enter a valid email address.')]),
  city: z.string().trim().max(100),
  countryCode: z.string(),
});
type Values = z.infer<typeof schema>;
const FIELDS = ['name', 'tagline', 'contactPhone', 'whatsAppNumber', 'website', 'email', 'city', 'countryCode'] as const;

const toForm = (p: AgencyProfile): Values => ({
  name: p.name,
  tagline: p.tagline ?? '',
  contactPhone: p.contactPhone ?? '',
  whatsAppNumber: p.whatsAppNumber ?? '',
  website: p.website ?? '',
  email: p.email ?? '',
  city: p.city ?? '',
  countryCode: p.countryCode ?? '',
});

const orNull = (value: string) => (value.trim() ? value.trim() : null);

export function AgencyProfileForm() {
  const settings = useSettings();
  const update = useUpdateProfile();
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: toForm({ name: '', tagline: null, contactPhone: null, whatsAppNumber: null, website: null, email: null, city: null, countryCode: null }) });
  const { errors, isDirty } = form.formState;

  useEffect(() => {
    if (settings.data) form.reset(toForm(settings.data.profile));
  }, [settings.data, form]);

  const onSubmit = form.handleSubmit((values) =>
    update.mutate(
      {
        name: values.name.trim(),
        tagline: orNull(values.tagline),
        contactPhone: orNull(values.contactPhone),
        whatsAppNumber: orNull(values.whatsAppNumber),
        website: orNull(values.website),
        email: orNull(values.email),
        city: orNull(values.city),
        // '' clears the country; the API keeps it only when the field is left out entirely.
        countryCode: values.countryCode,
      },
      {
        onSuccess: (profile) => {
          form.reset(toForm(profile)); // shows the normalized website (https:// added)
          toast.success('Agency profile saved.');
        },
        onError: (error) => {
          if (!applyFieldErrors(error, form.setError, FIELDS)) toast.error(errorMessage(error));
        },
      },
    ),
  );

  if (settings.isPending) return <Skeleton className="h-96 w-full" />;
  if (settings.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(settings.error)}</AlertDescription>
      </Alert>
    );
  }

  const text = (name: (typeof FIELDS)[number], label: string, extra?: { placeholder?: string; hint?: string; type?: string; autoComplete?: string }) => (
    <Field data-invalid={!!errors[name]}>
      <FieldLabel htmlFor={name}>{label}</FieldLabel>
      <Input
        id={name}
        type={extra?.type ?? 'text'}
        placeholder={extra?.placeholder}
        autoComplete={extra?.autoComplete}
        aria-invalid={!!errors[name]}
        {...form.register(name)}
      />
      {extra?.hint && <FieldDescription>{extra.hint}</FieldDescription>}
      <FieldError errors={[errors[name]]} />
    </Field>
  );

  return (
    <div className="space-y-6">
      <form onSubmit={onSubmit} noValidate>
        <Card>
          <CardHeader>
            <CardTitle>Agency profile</CardTitle>
            <CardDescription>Your name and contact details appear on videos and image posts.</CardDescription>
          </CardHeader>
          <CardContent>
            <FieldGroup>
              <div className="grid gap-4 sm:grid-cols-2">
                {text('name', 'Agency name', { autoComplete: 'organization' })}
                {text('city', 'City', { placeholder: 'Lahore', autoComplete: 'address-level2' })}
              </div>
              <div className="grid gap-4 sm:grid-cols-2">
                {text('tagline', 'Tagline (optional)', { placeholder: 'Journeys made personal' })}
                <Field data-invalid={!!errors.countryCode}>
                  <FieldLabel htmlFor="countryCode">Country</FieldLabel>
                  <NativeSelect id="countryCode" aria-invalid={!!errors.countryCode} {...form.register('countryCode')}>
                    <option value="">Choose…</option>
                    {countryOptions().map(([code, name]) => (
                      <option key={code} value={code}>{name}</option>
                    ))}
                  </NativeSelect>
                  <FieldDescription>Lets WhatsApp chat links work with local numbers like 0300 1234567.</FieldDescription>
                  <FieldError errors={[errors.countryCode]} />
                </Field>
              </div>
              <div className="grid gap-4 sm:grid-cols-2">
                {text('whatsAppNumber', 'WhatsApp number', {
                  placeholder: '+92 300 1234567',
                  type: 'tel',
                  hint: 'Shown on posts as “WhatsApp +92…”. Preferred over the phone number.',
                })}
                {text('contactPhone', 'Phone', { placeholder: '+92 42 1234567', type: 'tel', autoComplete: 'tel' })}
              </div>
              <div className="grid gap-4 sm:grid-cols-2">
                {text('website', 'Website', { placeholder: 'sunrisetours.pk', autoComplete: 'url' })}
                {text('email', 'Contact email', { placeholder: 'bookings@sunrisetours.pk', type: 'email', autoComplete: 'email' })}
              </div>
              <Button type="submit" className="w-fit" disabled={update.isPending || !isDirty}>
                <Save className="size-4" />
                {update.isPending ? 'Saving…' : 'Save profile'}
              </Button>
            </FieldGroup>
          </CardContent>
        </Card>
      </form>

      <Card>
        <CardContent>
          <StorageMeter usedBytes={settings.data.storage.usedBytes} quotaBytes={settings.data.storage.quotaBytes} />
        </CardContent>
      </Card>
    </div>
  );
}
