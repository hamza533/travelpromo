'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { useQuery } from '@tanstack/react-query';
import { CalendarClock, Send } from 'lucide-react';
import Link from 'next/link';
import { useEffect } from 'react';
import { Controller, useForm, useWatch } from 'react-hook-form';
import { toast } from 'sonner';
import { z } from 'zod';
import { NativeSelect } from '@/components/native-select';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Dialog, DialogBody, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { defaultScheduleValue, formatInZone, toLocalInputValue } from '@/lib/time-zone';
import { isExpired, useMetaAccounts } from '@/features/meta-integrations/api';
import { useSettings } from '@/features/settings/api';
import { fetchWhatsAppLink, useWhatsAppSettings } from '@/features/whatsapp/api';
import { countryOptions } from '@/features/whatsapp/countries';
import { usePublishPost } from '../api';
import { FORMAT_LABELS, type Post } from '../types';

const schema = z
  .object({
    metaAccountId: z.string().min(1, 'Choose where to publish.'),
    publishToFacebook: z.boolean(),
    publishToInstagram: z.boolean(),
    caption: z.string().trim().max(2200, 'Instagram captions are limited to 2200 characters.'),
    createAd: z.boolean(),
    includeWhatsAppLink: z.boolean(),
    adGoal: z.enum(['Reach', 'WhatsAppChats']),
    adCountry: z.string(),
    dailyBudget: z.number({ error: 'Enter a number.' }).positive('Must be above 0.').optional(),
    when: z.enum(['now', 'later']),
    scheduledForLocal: z.string(),
  })
  .refine((v) => v.publishToFacebook || v.publishToInstagram || v.createAd, { path: ['publishToFacebook'], message: 'Choose Facebook, Instagram or an ad.' })
  .refine((v) => !v.createAd || v.dailyBudget !== undefined, { path: ['dailyBudget'], message: 'Set a daily budget for the ad.' })
  .refine((v) => v.when === 'now' || /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(v.scheduledForLocal), { path: ['scheduledForLocal'], message: 'Pick a date and time.' });

type Values = z.infer<typeof schema>;
const FIELDS = ['metaAccountId', 'publishToFacebook', 'publishToInstagram', 'dailyBudget', 'scheduledForLocal', 'adGoal'] as const;

type Props = {
  post: Post | null;
  onClose: () => void;
  /** Opens on "Schedule" with this "YYYY-MM-DDTHH:mm" (agency time zone), e.g. after a calendar drop. */
  initialScheduleLocal?: string | null;
};

/** Publish a post now or schedule it, to one Page's Facebook and/or Instagram (+ optional paused ad). */
export function PublishDialog({ post, onClose, initialScheduleLocal = null }: Props) {
  const accounts = useMetaAccounts();
  const agencySettings = useSettings().data;
  const timeZone = agencySettings?.preferences.timeZone ?? 'UTC';
  const agencyCountry = agencySettings?.profile.countryCode ?? null;
  const publish = usePublishPost(post?.id ?? '');
  const usable = accounts.data?.filter((a) => !isExpired(a)) ?? [];
  const isStory = post?.format === 'Story';

  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      metaAccountId: '', publishToFacebook: true, publishToInstagram: true, caption: '',
      createAd: false, includeWhatsAppLink: true, adGoal: 'Reach', adCountry: '', dailyBudget: undefined, when: 'now', scheduledForLocal: '',
    },
  });
  const { errors } = form.formState;
  const [metaAccountId, createAd, when, includeWhatsAppLink, adGoal] = useWatch({ control: form.control, name: ['metaAccountId', 'createAd', 'when', 'includeWhatsAppLink', 'adGoal'] });
  // The chat link this post would get (only asked for while chat links are on).
  const whatsApp = useWhatsAppSettings().data;
  const linksOn = whatsApp?.linksEnabled ?? false;
  const chatAdsOn = whatsApp?.clickToChatAdsEnabled ?? false;
  const whatsAppLink = useQuery({
    queryKey: ['whatsapp-link', 'posts', post?.id],
    queryFn: () => fetchWhatsAppLink('posts', post!.id),
    enabled: !!post && !isStory && linksOn,
  });
  const account = usable.find((a) => a.id === metaAccountId);

  // Re-seed whenever the dialog opens for a (different) post.
  useEffect(() => {
    if (!post) return;
    const only = usable.length === 1 ? usable[0] : undefined;
    form.reset({
      metaAccountId: only?.id ?? '',
      publishToFacebook: true,
      publishToInstagram: Boolean(only?.instagramBusinessAccountId ?? true),
      caption: post.caption,
      createAd: false,
      includeWhatsAppLink: true,
      adGoal: 'Reach',
      adCountry: agencyCountry ?? '',
      dailyBudget: undefined,
      when: initialScheduleLocal ? 'later' : 'now',
      scheduledForLocal: initialScheduleLocal ?? defaultScheduleValue(timeZone),
    });
    publish.reset();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- only when the dialog opens for a post
  }, [post?.id, usable.length, initialScheduleLocal]);

  // Pages without Instagram can't post there.
  useEffect(() => {
    if (account && !account.instagramBusinessAccountId) form.setValue('publishToInstagram', false);
  }, [account, form]);

  const onSubmit = form.handleSubmit((values) => {
    if (!post) return;
    publish.mutate(
      {
        metaAccountId: values.metaAccountId,
        publishToFacebook: values.publishToFacebook,
        publishToInstagram: values.publishToInstagram,
        captionOverride: values.caption === post.caption ? null : values.caption,
        createAd: values.createAd,
        dailyBudget: values.createAd ? (values.dailyBudget ?? null) : null,
        includeWhatsAppLink: whatsAppLink.data?.available ? values.includeWhatsAppLink : undefined,
        adGoal: values.createAd ? values.adGoal : undefined,
        adCountries: values.createAd && values.adCountry ? [values.adCountry] : undefined,
        scheduledForLocal: values.when === 'later' ? values.scheduledForLocal : null,
      },
      {
        onSuccess: (publication) => {
          if (publication.status === 'Scheduled' && values.when === 'later')
            toast.success(`Scheduled for ${formatInZone(publication.scheduledForUtc, timeZone)}.`);
          else if (publication.lastError) toast.error(publication.lastError);
          else toast.success('Publishing to Meta — the result appears on the post shortly.');
          onClose();
        },
        onError: (error) => applyFieldErrors(error, form.setError, FIELDS),
      },
    );
  });

  const checkbox = (name: 'publishToFacebook' | 'publishToInstagram' | 'createAd' | 'includeWhatsAppLink', label: string, disabled = false) => (
    <Field orientation="horizontal">
      <Controller
        control={form.control}
        name={name}
        render={({ field }) => (
          <Checkbox
            id={name}
            aria-labelledby={`${name}-label`}
            checked={field.value}
            disabled={disabled}
            onCheckedChange={(checked) => field.onChange(checked === true)}
          />
        )}
      />
      <FieldLabel id={`${name}-label`} htmlFor={name} className={cn('font-normal', disabled && 'text-muted-foreground')}>
        {label}
      </FieldLabel>
    </Field>
  );

  return (
    <Dialog open={post !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>Publish {post ? FORMAT_LABELS[post.format].toLowerCase() : 'post'}</DialogTitle>
          <DialogDescription>
            Posts go out on Facebook and Instagram. Ads are created <strong>paused</strong> — nothing is spent until you
            activate them in Meta Ads Manager.
          </DialogDescription>
        </DialogHeader>

        <DialogBody>
        {accounts.data && usable.length === 0 ? (
          <Alert>
            <AlertDescription>
              {accounts.data.length > 0 ? 'Your Facebook Page connection has expired.' : 'No Facebook Page is connected yet.'}{' '}
              <Link href="/integrations" className="font-medium underline underline-offset-4">{accounts.data.length > 0 ? 'Reconnect it' : 'Connect a Facebook Page'}</Link> first.
            </AlertDescription>
          </Alert>
        ) : (
          <form id="publish-form" method="post" onSubmit={onSubmit} noValidate>
            <FieldGroup>
              <Field data-invalid={!!errors.metaAccountId}>
                <FieldLabel htmlFor="metaAccountId">Page</FieldLabel>
                <NativeSelect id="metaAccountId" aria-invalid={!!errors.metaAccountId} {...form.register('metaAccountId')}>
                  <option value="">Choose a Page…</option>
                  {usable.map((a) => (
                    <option key={a.id} value={a.id}>
                      {a.pageName}
                      {a.instagramBusinessAccountId ? ' + Instagram' : ''}
                    </option>
                  ))}
                </NativeSelect>
                <FieldError errors={[errors.metaAccountId]} />
              </Field>

              <div className="space-y-2">
                {checkbox('publishToFacebook', `Facebook ${isStory ? 'story' : post?.format === 'Reel' ? 'reel' : 'post'}`)}
                {checkbox(
                  'publishToInstagram',
                  `Instagram ${isStory ? 'story' : post?.format === 'Reel' ? 'reel' : 'post'}${account && !account.instagramBusinessAccountId ? ' — no Instagram account on this Page' : ''}`,
                  !!account && !account.instagramBusinessAccountId,
                )}
                {/* Ads are built from one video or photo: not for stories or carousels. */}
                {(post?.format === 'Reel' || post?.format === 'ImagePost') &&
                  checkbox('createAd', `Also create a paid ad (paused)${account && !account.adAccountId ? ' — no ad account on this Page' : ''}`, !!account && !account.adAccountId)}
                <FieldError errors={[errors.publishToFacebook]} />
              </div>

              {createAd && (
                <Field data-invalid={!!errors.dailyBudget}>
                  <FieldLabel htmlFor="dailyBudget">Daily ad budget</FieldLabel>
                  <Input
                    id="dailyBudget"
                    type="number"
                    min={1}
                    step="0.01"
                    aria-invalid={!!errors.dailyBudget}
                    {...form.register('dailyBudget', { setValueAs: (v: string) => (v === '' ? undefined : Number(v)) })}
                  />
                  <FieldDescription>In your ad account’s billing currency.</FieldDescription>
                  <FieldError errors={[errors.dailyBudget]} />
                </Field>
              )}

              {createAd && (
                <div className="grid gap-4 sm:grid-cols-2">
                  {chatAdsOn && (
                    <Field data-invalid={!!errors.adGoal}>
                      <FieldLabel htmlFor="adGoal">Ad goal</FieldLabel>
                      <NativeSelect id="adGoal" aria-invalid={!!errors.adGoal} {...form.register('adGoal')}>
                        <option value="Reach">Reach more people</option>
                        <option value="WhatsAppChats">Get WhatsApp chats</option>
                      </NativeSelect>
                      {adGoal === 'WhatsAppChats' && (
                        <FieldDescription>The ad’s button opens a WhatsApp chat with you about this tour.</FieldDescription>
                      )}
                      <FieldError errors={[errors.adGoal]} />
                    </Field>
                  )}
                  <Field>
                    <FieldLabel htmlFor="adCountry">Show the ad in</FieldLabel>
                    <NativeSelect id="adCountry" {...form.register('adCountry')}>
                      {!agencyCountry && <option value="">United States (set your country in Agency profile)</option>}
                      {countryOptions().map(([code, name]) => (
                        <option key={code} value={code}>{name}</option>
                      ))}
                    </NativeSelect>
                  </Field>
                </div>
              )}

              {!isStory && (
                <Field data-invalid={!!errors.caption}>
                  <FieldLabel htmlFor="caption">Caption</FieldLabel>
                  <Textarea id="caption" rows={4} aria-invalid={!!errors.caption} {...form.register('caption')} />
                  <FieldDescription>Hashtags from the post are appended automatically.</FieldDescription>
                  <FieldError errors={[errors.caption]} />
                </Field>
              )}

              {!isStory && whatsAppLink.data?.available && (
                <div className="space-y-2 rounded-xl border border-emerald-200 bg-emerald-50/60 p-3 dark:border-emerald-900 dark:bg-emerald-950/20">
                  {checkbox('includeWhatsAppLink', 'Add a WhatsApp chat link')}
                  {includeWhatsAppLink && (
                    <p className="text-xs text-muted-foreground">
                      Facebook gets a tap-to-chat link; Instagram gets your number as text, because Instagram captions don’t open links.
                      The chat opens with: “{whatsAppLink.data.message}”
                    </p>
                  )}
                </div>
              )}

              <fieldset className="space-y-3">
                <legend className="mb-2 text-sm font-medium">When</legend>
                <div className="grid grid-cols-2 gap-2">
                  {(['now', 'later'] as const).map((option) => (
                    <label
                      key={option}
                      className={cn(
                        'flex cursor-pointer items-center gap-2 rounded-lg border p-3 text-sm',
                        when === option && 'border-primary bg-primary/5',
                      )}
                    >
                      <input type="radio" value={option} className="accent-primary" {...form.register('when')} />
                      {option === 'now' ? <Send className="size-4" /> : <CalendarClock className="size-4" />}
                      {option === 'now' ? 'Publish now' : 'Schedule'}
                    </label>
                  ))}
                </div>
                {when === 'later' && (
                  <Field data-invalid={!!errors.scheduledForLocal}>
                    <FieldLabel htmlFor="scheduledForLocal">Date &amp; time</FieldLabel>
                    <Input
                      id="scheduledForLocal"
                      type="datetime-local"
                      min={toLocalInputValue(new Date(), timeZone)}
                      aria-invalid={!!errors.scheduledForLocal}
                      {...form.register('scheduledForLocal')}
                    />
                    <FieldDescription>
                      In your agency’s time zone, {timeZone.replaceAll('_', ' ')} (change it in{' '}
                      <Link href="/settings/preferences" className="underline underline-offset-4">Preferences</Link>).
                    </FieldDescription>
                    <FieldError errors={[errors.scheduledForLocal]} />
                  </Field>
                )}
              </fieldset>

              {publish.isError && (
                <Alert variant="destructive">
                  <AlertDescription>{errorMessage(publish.error)}</AlertDescription>
                </Alert>
              )}
            </FieldGroup>
          </form>
        )}
        </DialogBody>

        <DialogFooter>
          <Button variant="ghost" onClick={onClose}>Cancel</Button>
          <Button type="submit" form="publish-form" disabled={publish.isPending || usable.length === 0}>
            {when === 'later' ? <CalendarClock className="size-4" /> : <Send className="size-4" />}
            {publish.isPending ? 'Working…' : when === 'later' ? 'Schedule' : 'Publish now'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
