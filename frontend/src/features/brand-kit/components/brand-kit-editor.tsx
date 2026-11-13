'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { Save } from 'lucide-react';
import dynamic from 'next/dynamic';
import { useEffect, useMemo } from 'react';
import { Controller, useForm, useWatch, type Control } from 'react-hook-form';
import { toast } from 'sonner';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { useDebouncedValue } from '@/hooks/use-debounced-value';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { LogoUploader } from '@/features/settings/components/logo-uploader';
import { useSettings, type AgencyProfile } from '@/features/settings/api';
import type { BrandKitProps } from '@/remotion/types';
import { useBrandKit, useSaveBrandKit } from '../api';
import { BRAND_KIT_FIELDS, brandKitSchema, FONT_SUGGESTIONS, type BrandKitFormValues } from '../schema';

// The Player touches browser APIs, so it only renders on the client.
const BrandPreview = dynamic(() => import('./brand-preview'), {
  ssr: false,
  loading: () => <Skeleton className="aspect-[9/16] w-full rounded-xl" />,
});

const HEX = /^#[0-9A-Fa-f]{6}$/;

const COLOR_FIELDS = [
  { name: 'primaryColor', label: 'Primary', hint: 'Caption boxes, outro background' },
  { name: 'secondaryColor', label: 'Secondary', hint: 'Backgrounds and gradient end' },
  { name: 'accentColor', label: 'Accent', hint: 'Price badge and call-to-action button' },
] as const;

export function BrandKitEditor() {
  const brandKit = useBrandKit();
  const settings = useSettings();
  const save = useSaveBrandKit();

  const form = useForm<BrandKitFormValues>({
    resolver: zodResolver(brandKitSchema),
    defaultValues: { primaryColor: '#0EA5E9', secondaryColor: '#0F172A', accentColor: '#F97316', fontFamily: 'Montserrat' },
  });
  const { errors, isDirty } = form.formState;

  useEffect(() => {
    if (brandKit.data) {
      const { primaryColor, secondaryColor, accentColor, fontFamily } = brandKit.data;
      form.reset({ primaryColor, secondaryColor, accentColor, fontFamily });
    }
  }, [brandKit.data, form]);

  const onSubmit = form.handleSubmit((values) =>
    save.mutate(values, {
      onSuccess: () => toast.success('Brand kit saved — new videos will use it.'),
      onError: (error) => {
        if (!applyFieldErrors(error, form.setError, BRAND_KIT_FIELDS)) toast.error(errorMessage(error));
      },
    }),
  );

  if (brandKit.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(brandKit.error)}</AlertDescription>
      </Alert>
    );
  }

  return (
    <div className="grid items-start gap-8 xl:grid-cols-[minmax(0,1fr)_320px]">
      <div className="space-y-6">
        <Card>
          <CardHeader>
            <CardTitle>Logo</CardTitle>
            <CardDescription>Placed on every video and image post.</CardDescription>
          </CardHeader>
          <CardContent>
            {brandKit.data ? (
              <LogoUploader logoUrl={brandKit.data.logoUrl} agencyName={brandKit.data.agencyName} />
            ) : (
              <Skeleton className="h-28 w-full" />
            )}
          </CardContent>
        </Card>

        <form onSubmit={onSubmit} noValidate>
          <Card>
            <CardHeader>
              <CardTitle>Colors &amp; font</CardTitle>
              <CardDescription>Changes preview instantly; save to use them for new renders.</CardDescription>
            </CardHeader>
            <CardContent>
              <FieldGroup>
                <div className="grid gap-4 sm:grid-cols-3">
                  {COLOR_FIELDS.map(({ name, label, hint }) => (
                    <Controller
                      key={name}
                      control={form.control}
                      name={name}
                      render={({ field, fieldState }) => (
                        <Field data-invalid={fieldState.invalid}>
                          <FieldLabel htmlFor={name}>{label}</FieldLabel>
                          <div className="flex gap-2">
                            <input
                              type="color"
                              aria-label={`${label} color picker`}
                              value={HEX.test(field.value) ? field.value : '#000000'}
                              onChange={(e) => field.onChange(e.target.value.toUpperCase())}
                              className="h-9 w-11 shrink-0 cursor-pointer rounded-md border bg-transparent p-1"
                            />
                            <Input
                              id={name}
                              value={field.value}
                              onChange={(e) => field.onChange(e.target.value)}
                              onBlur={field.onBlur}
                              maxLength={7}
                              className="font-mono uppercase"
                              aria-invalid={fieldState.invalid}
                            />
                          </div>
                          <FieldDescription>{hint}</FieldDescription>
                          <FieldError errors={[fieldState.error]} />
                        </Field>
                      )}
                    />
                  ))}
                </div>

                <Field data-invalid={!!errors.fontFamily}>
                  <FieldLabel htmlFor="fontFamily">Font</FieldLabel>
                  <Input id="fontFamily" list="font-suggestions" aria-invalid={!!errors.fontFamily} {...form.register('fontFamily')} />
                  <datalist id="font-suggestions">
                    {FONT_SUGGESTIONS.map((f) => (
                      <option key={f} value={f} />
                    ))}
                  </datalist>
                  <FieldDescription>
                    Any family from{' '}
                    <a href="https://fonts.google.com" target="_blank" rel="noreferrer" className="underline underline-offset-4">
                      Google Fonts
                    </a>
                    , typed exactly as listed there.
                  </FieldDescription>
                  <FieldError errors={[errors.fontFamily]} />
                </Field>

                <Button type="submit" className="w-fit" disabled={save.isPending || !isDirty}>
                  <Save className="size-4" />
                  {save.isPending ? 'Saving…' : 'Save colors & font'}
                </Button>
              </FieldGroup>
            </CardContent>
          </Card>
        </form>
      </div>

      <div className="space-y-2 xl:sticky xl:top-20">
        <p className="text-sm font-medium">Live preview</p>
        {brandKit.data ? (
          <LivePreview
            control={form.control}
            agencyName={brandKit.data.agencyName}
            logoUrl={brandKit.data.logoUrl}
            profile={settings.data?.profile}
          />
        ) : (
          <Skeleton className="aspect-[9/16] w-full rounded-xl" />
        )}
      </div>
    </div>
  );
}

/** Feeds valid form values into the Player; the font is debounced so typing doesn't fetch every keystroke. */
function LivePreview({
  control,
  agencyName,
  logoUrl,
  profile,
}: {
  control: Control<BrandKitFormValues>;
  agencyName: string;
  logoUrl: string | null;
  profile?: AgencyProfile;
}) {
  const [primaryColor, secondaryColor, accentColor, fontFamily] = useWatch({
    control,
    name: ['primaryColor', 'secondaryColor', 'accentColor', 'fontFamily'],
  });
  const debouncedFont = useDebouncedValue(fontFamily, 600);

  // Stable identity unless a value changes, so the Player only re-renders when the brand does.
  const brandKit = useMemo<BrandKitProps>(() => {
    const color = (value: string, fallback: string) => (HEX.test(value) ? value : fallback);
    return {
      agencyName,
      logoUrl,
      primaryColor: color(primaryColor, '#0EA5E9'),
      secondaryColor: color(secondaryColor, '#0F172A'),
      accentColor: color(accentColor, '#F97316'),
      fontFamily: debouncedFont.trim() || 'Montserrat',
      tagline: profile?.tagline,
      contactPhone: profile?.contactPhone,
      whatsAppNumber: profile?.whatsAppNumber,
      website: profile?.website,
    };
  }, [agencyName, logoUrl, primaryColor, secondaryColor, accentColor, debouncedFont, profile]);

  return <BrandPreview brandKit={brandKit} />;
}
