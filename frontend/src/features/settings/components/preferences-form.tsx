'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { LocateFixed, Save, Wand2 } from 'lucide-react';
import { useEffect, useMemo } from 'react';
import { Controller, useForm, useWatch } from 'react-hook-form';
import { toast } from 'sonner';
import { z } from 'zod';
import { NativeSelect } from '@/components/native-select';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Checkbox } from '@/components/ui/checkbox';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { CURRENCIES } from '@/features/campaigns/schemas';
import { usd, useAiVideoUsage, useSettings, useUpdatePreferences, type AiVideoUsage, type Preferences, type ToneOfVoice } from '../api';

const LANGUAGES = [
  'English', 'Urdu', 'Arabic', 'Hindi', 'Turkish', 'Indonesian', 'Malay', 'Spanish', 'French', 'German',
  'Italian', 'Portuguese', 'Russian', 'Chinese', 'Japanese', 'Thai', 'Bengali', 'Persian',
];

const TONES: { value: ToneOfVoice; label: string }[] = [
  { value: 'Friendly', label: 'Friendly — warm and conversational' },
  { value: 'Luxury', label: 'Luxury — refined and exclusive' },
  { value: 'Adventurous', label: 'Adventurous — bold and energetic' },
  { value: 'Professional', label: 'Professional — clear and trustworthy' },
];

const schema = z.object({
  captionLanguage: z.string().min(1),
  toneOfVoice: z.enum(['Friendly', 'Luxury', 'Adventurous', 'Professional']),
  defaultCurrency: z.string().regex(/^[A-Z]{3}$/),
  timeZone: z.string().min(1, 'Pick a time zone.'),
  hashtags: z
    .string()
    .refine((text) => splitTags(text).length <= 15, 'At most 15 default hashtags.')
    .refine((text) => splitTags(text).every((t) => /^[\p{L}\p{N}_]{1,50}$/u.test(t)), 'Hashtags can only contain letters, numbers and _.'),
  defaultCallToAction: z.string().trim().min(1, 'Add a call to action.').max(40),
  useEmojis: z.boolean(),
  allowGenerativeVideo: z.boolean(),
  monthlyAiClipLimit: z.number({ error: 'Enter a number.' }).int('Whole clips only.').min(0).max(500, 'At most 500 clips a month.'),
});
type Values = z.infer<typeof schema>;
const FIELDS = ['captionLanguage', 'toneOfVoice', 'defaultCurrency', 'timeZone', 'defaultCallToAction', 'monthlyAiClipLimit'] as const;

/** "#travel, bali  adventure" → ["travel", "bali", "adventure"] */
function splitTags(text: string): string[] {
  return text
    .split(/[\s,]+/)
    .map((t) => t.replace(/^#+/, ''))
    .filter(Boolean);
}

const toForm = (p: Preferences): Values => ({
  captionLanguage: p.captionLanguage,
  toneOfVoice: p.toneOfVoice,
  defaultCurrency: p.defaultCurrency,
  timeZone: p.timeZone,
  hashtags: p.defaultHashtags.map((t) => `#${t}`).join(' '),
  defaultCallToAction: p.defaultCallToAction,
  useEmojis: p.useEmojis,
  allowGenerativeVideo: p.allowGenerativeVideo,
  monthlyAiClipLimit: p.monthlyAiClipLimit,
});

/** This month's AI clips against the limit; the fill turns amber, then red, as it runs out. */
function AiUsageMeter({ usage }: { usage: AiVideoUsage }) {
  const share = usage.monthlyLimit > 0 ? Math.min(1, usage.clipsUsed / usage.monthlyLimit) : 1;
  const fill = share >= 0.9 ? 'bg-red-500' : share >= 0.7 ? 'bg-amber-400' : 'bg-coral-500';
  return (
    <div className="space-y-1.5 rounded-xl bg-muted/50 p-3 text-sm">
      <div className="flex items-baseline justify-between gap-2">
        <span className="font-medium">This month</span>
        <span className="text-xs text-muted-foreground tabular-nums">
          {usage.clipsUsed} of {usage.monthlyLimit} clips · ≈ {usd.format(usage.estimatedSpendThisMonthUsd)} spent
        </span>
      </div>
      <div
        className="h-2 overflow-hidden rounded-full bg-coral-100 dark:bg-coral-400/15"
        role="meter"
        aria-label="AI clips used this month"
        aria-valuemin={0}
        aria-valuemax={usage.monthlyLimit}
        aria-valuenow={usage.clipsUsed}
      >
        <div className={`h-full rounded-full ${fill}`} style={{ width: `${share * 100}%` }} />
      </div>
      <p className="text-xs text-muted-foreground">
        {usage.remaining} left this month. Spend is an estimate of about ${usage.pricePerSecondUsd.toFixed(2)} per second of video.
      </p>
    </div>
  );
}

export function PreferencesForm() {
  const settings = useSettings();
  const update = useUpdatePreferences();
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      captionLanguage: 'English', toneOfVoice: 'Friendly', defaultCurrency: 'USD', timeZone: 'UTC',
      hashtags: '', defaultCallToAction: 'Book now', useEmojis: false, allowGenerativeVideo: false, monthlyAiClipLimit: 30,
    },
  });
  const { errors, isDirty } = form.formState;
  const usage = useAiVideoUsage();
  const allowAi = useWatch({ control: form.control, name: 'allowGenerativeVideo' });
  const limit = useWatch({ control: form.control, name: 'monthlyAiClipLimit' });

  useEffect(() => {
    if (settings.data) form.reset(toForm(settings.data.preferences));
  }, [settings.data, form]);

  const savedZone = settings.data?.preferences.timeZone;
  const timeZones = useMemo(() => {
    const zones = new Set(Intl.supportedValuesOf('timeZone'));
    zones.add('UTC');
    if (savedZone) zones.add(savedZone);
    return [...zones].sort();
  }, [savedZone]);

  const onSubmit = form.handleSubmit((values) =>
    update.mutate(
      { ...values, defaultCallToAction: values.defaultCallToAction.trim(), defaultHashtags: splitTags(values.hashtags) },
      {
        onSuccess: (preferences) => {
          form.reset(toForm(preferences));
          toast.success('Preferences saved — new posts will use them.');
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

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-6">
      <Card>
        <CardHeader>
          <CardTitle>Writing style</CardTitle>
          <CardDescription>How the AI writes hooks, captions and on-screen text.</CardDescription>
        </CardHeader>
        <CardContent>
          <FieldGroup>
            <div className="grid gap-4 sm:grid-cols-2">
              <Field>
                <FieldLabel htmlFor="captionLanguage">Language</FieldLabel>
                <NativeSelect id="captionLanguage" {...form.register('captionLanguage')}>
                  {[...new Set([...LANGUAGES, settings.data.preferences.captionLanguage])].map((l) => (
                    <option key={l} value={l}>{l}</option>
                  ))}
                </NativeSelect>
              </Field>
              <Field>
                <FieldLabel htmlFor="toneOfVoice">Tone of voice</FieldLabel>
                <NativeSelect id="toneOfVoice" {...form.register('toneOfVoice')}>
                  {TONES.map((t) => (
                    <option key={t.value} value={t.value}>{t.label}</option>
                  ))}
                </NativeSelect>
              </Field>
            </div>
            <Field data-invalid={!!errors.hashtags}>
              <FieldLabel htmlFor="hashtags">Default hashtags</FieldLabel>
              <Input id="hashtags" placeholder="#SunriseTours #TravelPakistan" aria-invalid={!!errors.hashtags} {...form.register('hashtags')} />
              <FieldDescription>Added to every caption, before the AI’s suggestions.</FieldDescription>
              <FieldError errors={[errors.hashtags]} />
            </Field>
            <div className="grid gap-4 sm:grid-cols-2">
              <Field data-invalid={!!errors.defaultCallToAction}>
                <FieldLabel htmlFor="defaultCallToAction">Call to action</FieldLabel>
                <Input id="defaultCallToAction" maxLength={40} aria-invalid={!!errors.defaultCallToAction} {...form.register('defaultCallToAction')} />
                <FieldDescription>Used on the closing card, e.g. “Book now”, “DM to reserve”.</FieldDescription>
                <FieldError errors={[errors.defaultCallToAction]} />
              </Field>
              <Field orientation="horizontal" className="self-center">
                <Controller
                  control={form.control}
                  name="useEmojis"
                  render={({ field }) => (
                    <Checkbox id="useEmojis" aria-labelledby="useEmojis-label" checked={field.value} onCheckedChange={(v) => field.onChange(v === true)} />
                  )}
                />
                <FieldLabel id="useEmojis-label" htmlFor="useEmojis" className="font-normal">Use emojis in captions</FieldLabel>
              </Field>
            </div>
          </FieldGroup>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Defaults</CardTitle>
          <CardDescription>Pre-filled when you create a tour and schedule posts.</CardDescription>
        </CardHeader>
        <CardContent>
          <FieldGroup>
            <div className="grid gap-4 sm:grid-cols-2">
              <Field>
                <FieldLabel htmlFor="defaultCurrency">Currency</FieldLabel>
                <NativeSelect id="defaultCurrency" {...form.register('defaultCurrency')}>
                  {[...new Set([...CURRENCIES, settings.data.preferences.defaultCurrency])].map((c) => (
                    <option key={c} value={c}>{c}</option>
                  ))}
                </NativeSelect>
              </Field>
              <Field data-invalid={!!errors.timeZone}>
                <FieldLabel htmlFor="timeZone">Time zone</FieldLabel>
                <div className="flex gap-2">
                  <NativeSelect id="timeZone" aria-invalid={!!errors.timeZone} {...form.register('timeZone')}>
                    {timeZones.map((z) => (
                      <option key={z} value={z}>{z.replaceAll('_', ' ')}</option>
                    ))}
                  </NativeSelect>
                  <Button
                    type="button"
                    variant="outline"
                    size="icon"
                    aria-label="Use this device’s time zone"
                    title="Use this device’s time zone"
                    onClick={() => form.setValue('timeZone', Intl.DateTimeFormat().resolvedOptions().timeZone, { shouldDirty: true })}
                  >
                    <LocateFixed className="size-4" />
                  </Button>
                </div>
                <FieldDescription>Scheduled posts go out at this local time.</FieldDescription>
                <FieldError errors={[errors.timeZone]} />
              </Field>
            </div>
          </FieldGroup>
        </CardContent>
      </Card>

      <Card className="overflow-hidden">
        <div className="h-1.5 bg-linear-to-r from-coral-500 via-pink-500 to-violet-500" />
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <Wand2 className="size-4 text-coral-500" aria-hidden="true" /> AI video clips
          </CardTitle>
          <CardDescription>
            By default videos use real stock footage, free of charge. With this on, the studio also offers <strong>AI-generated</strong>{' '}
            footage: short vertical clips made for the opening scenes of each video. It’s a paid extra, charged per second of video, so
            you set a monthly limit.
          </CardDescription>
        </CardHeader>
        <CardContent>
          <FieldGroup>
            <Field orientation="horizontal">
              <Controller
                control={form.control}
                name="allowGenerativeVideo"
                render={({ field }) => (
                  <Checkbox
                    id="allowGenerativeVideo"
                    aria-labelledby="allowGenerativeVideo-label"
                    checked={field.value}
                    onCheckedChange={(v) => field.onChange(v === true)}
                  />
                )}
              />
              <FieldLabel id="allowGenerativeVideo-label" htmlFor="allowGenerativeVideo" className="font-normal">
                Offer AI-generated footage when creating videos (paid)
              </FieldLabel>
            </Field>
            {allowAi && (
              <Field data-invalid={!!errors.monthlyAiClipLimit} className="max-w-xs">
                <FieldLabel htmlFor="monthlyAiClipLimit">Monthly clip limit</FieldLabel>
                <Input
                  id="monthlyAiClipLimit"
                  type="number"
                  inputMode="numeric"
                  min={0}
                  max={500}
                  aria-invalid={!!errors.monthlyAiClipLimit}
                  {...form.register('monthlyAiClipLimit', { valueAsNumber: true })}
                />
                {usage.data && (
                  <FieldDescription>
                    Caps spend at about {usd.format((Number.isFinite(limit) ? limit : 0) * usage.data.clipSeconds * usage.data.pricePerSecondUsd)} a
                    month. A generation uses up to {usage.data.maxClipsPerRound} clips.
                  </FieldDescription>
                )}
                <FieldError errors={[errors.monthlyAiClipLimit]} />
              </Field>
            )}
            {usage.data && (usage.data.allowed || usage.data.clipsUsed > 0) && <AiUsageMeter usage={usage.data} />}
          </FieldGroup>
        </CardContent>
      </Card>

      <Button type="submit" disabled={update.isPending || !isDirty}>
        <Save className="size-4" />
        {update.isPending ? 'Saving…' : 'Save preferences'}
      </Button>
    </form>
  );
}
