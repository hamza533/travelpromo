'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { Save } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import { toast } from 'sonner';
import { NativeSelect } from '@/components/native-select';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Dialog, DialogBody, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { CAMPAIGN_FIELDS, campaignSchema, CURRENCIES, splitLines, type CampaignFormValues } from '@/features/campaigns/schemas';
import { useSettings } from '@/features/settings/api';
import { useSaveTour } from '../api';
import type { Tour } from '../types';
import { PriceBasisField } from './price-basis-field';

const toValues = (tour: Tour | null, currency: string): CampaignFormValues => ({
  title: tour?.title ?? '',
  destination: tour?.destination ?? '',
  durationDays: tour?.durationDays ?? 7,
  priceFrom: tour?.priceFrom ?? (undefined as unknown as number),
  currency: tour?.currency ?? currency,
  priceBasis: tour?.priceBasis ?? 'PerPerson',
  itinerary: tour?.itinerary ?? '',
  highlights: tour?.highlights.join('\n') ?? '',
  targetAudience: tour?.targetAudience ?? '',
});

const extraOf = (tour: Tour | null) => ({
  inclusions: tour?.inclusions?.join('\n') ?? '',
  exclusions: tour?.exclusions?.join('\n') ?? '',
  departures: tour?.departures ?? '',
  assistantNotes: tour?.assistantNotes ?? '',
});

/** Create (tour = null) or edit a catalog tour. */
export function TourFormDialog({ open, tour, onClose }: { open: boolean; tour: Tour | null; onClose: () => void }) {
  const save = useSaveTour();
  const defaultCurrency = useSettings().data?.preferences.defaultCurrency ?? 'USD';
  const form = useForm<CampaignFormValues>({ resolver: zodResolver(campaignSchema), defaultValues: toValues(tour, defaultCurrency) });
  const { errors } = form.formState;
  // Assistant details live beside the shared tour/campaign form (campaigns don't have them).
  const [extra, setExtra] = useState(() => extraOf(tour));
  // Re-seed when the dialog opens for a (different) tour, during render rather than in an effect.
  const seedKey = `${open}-${tour?.id ?? "new"}`;
  const [seededFor, setSeededFor] = useState(seedKey);
  if (seededFor !== seedKey) {
    setSeededFor(seedKey);
    setExtra(extraOf(tour));
  }

  useEffect(() => {
    if (open) {
      form.reset(toValues(tour, defaultCurrency));
      save.reset();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- re-seed only when the dialog opens
  }, [open, tour?.id]);

  const onSubmit = form.handleSubmit((values) =>
    save.mutate(
      {
        id: tour?.id,
        body: {
          ...values,
          highlights: splitLines(values.highlights),
          targetAudience: values.targetAudience || null,
          inclusions: splitLines(extra.inclusions),
          exclusions: splitLines(extra.exclusions),
          departures: extra.departures.trim(),
          assistantNotes: extra.assistantNotes.trim(),
        },
      },
      {
        onSuccess: () => {
          toast.success(tour ? 'Tour updated.' : 'Tour saved to your catalog.');
          onClose();
        },
        onError: (error) => applyFieldErrors(error, form.setError, CAMPAIGN_FIELDS),
      },
    ),
  );

  return (
    <Dialog open={open} onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>{tour ? 'Edit tour' : 'New tour'}</DialogTitle>
          <DialogDescription>
            Saved tours can be turned into content again and again. Edits don’t change drafts you already generated.
          </DialogDescription>
        </DialogHeader>

        <DialogBody>

        <form id="tour-form" method="post" onSubmit={onSubmit} noValidate>
          <FieldGroup>
            <Field data-invalid={!!errors.title}>
              <FieldLabel htmlFor="tour-title">Package name</FieldLabel>
              <Input id="tour-title" placeholder="7 Days in Bali" aria-invalid={!!errors.title} {...form.register('title')} />
              <FieldError errors={[errors.title]} />
            </Field>
            <Field data-invalid={!!errors.destination}>
              <FieldLabel htmlFor="tour-destination">Destination</FieldLabel>
              <Input id="tour-destination" placeholder="Bali, Indonesia" aria-invalid={!!errors.destination} {...form.register('destination')} />
              <FieldError errors={[errors.destination]} />
            </Field>
            <div className="grid gap-4 sm:grid-cols-3">
              <Field data-invalid={!!errors.durationDays}>
                <FieldLabel htmlFor="tour-days">Days</FieldLabel>
                <Input id="tour-days" type="number" min={1} max={60} aria-invalid={!!errors.durationDays} {...form.register('durationDays', { valueAsNumber: true })} />
                <FieldError errors={[errors.durationDays]} />
              </Field>
              <Field data-invalid={!!errors.priceFrom}>
                <FieldLabel htmlFor="tour-price">Price</FieldLabel>
                <Input id="tour-price" type="number" min={0} step="0.01" aria-invalid={!!errors.priceFrom} {...form.register('priceFrom', { valueAsNumber: true })} />
                <FieldError errors={[errors.priceFrom]} />
              </Field>
              <Field data-invalid={!!errors.currency}>
                <FieldLabel htmlFor="tour-currency">Currency</FieldLabel>
                <NativeSelect id="tour-currency" {...form.register('currency')}>
                  {CURRENCIES.map((c) => (
                    <option key={c} value={c}>
                      {c}
                    </option>
                  ))}
                </NativeSelect>
                <FieldError errors={[errors.currency]} />
              </Field>
            </div>
            <PriceBasisField control={form.control} idPrefix="tour" />
            <Field data-invalid={!!errors.itinerary}>
              <FieldLabel htmlFor="tour-itinerary">Day-by-day itinerary</FieldLabel>
              <Textarea id="tour-itinerary" rows={7} aria-invalid={!!errors.itinerary} {...form.register('itinerary')} />
              <FieldError errors={[errors.itinerary]} />
            </Field>
            <Field data-invalid={!!errors.highlights}>
              <FieldLabel htmlFor="tour-highlights">Highlights</FieldLabel>
              <Textarea id="tour-highlights" rows={3} aria-invalid={!!errors.highlights} {...form.register('highlights')} />
              <FieldDescription>One per line, up to 10.</FieldDescription>
              <FieldError errors={[errors.highlights]} />
            </Field>
            <Field data-invalid={!!errors.targetAudience}>
              <FieldLabel htmlFor="tour-audience">Target audience (optional)</FieldLabel>
              <Input id="tour-audience" placeholder="Couples aged 25-40" {...form.register('targetAudience')} />
            </Field>
            <details className="rounded-xl border bg-violet-50/40 p-3 dark:bg-violet-950/10" open={!!(extra.inclusions || extra.exclusions || extra.departures || extra.assistantNotes)}>
              <summary className="cursor-pointer text-sm font-medium text-violet-900 dark:text-violet-200">For the WhatsApp assistant (optional)</summary>
              <FieldDescription className="mt-1">The assistant only quotes what you write here and in the tour above.</FieldDescription>
              <div className="mt-3 grid gap-4 sm:grid-cols-2">
                <Field>
                  <FieldLabel htmlFor="tour-inclusions">Included</FieldLabel>
                  <Textarea id="tour-inclusions" rows={3} placeholder={'Hotel stays\nBreakfast and dinner\n4x4 transport'} value={extra.inclusions}
                    onChange={(e) => setExtra({ ...extra, inclusions: e.target.value })} />
                  <FieldDescription>One per line.</FieldDescription>
                </Field>
                <Field>
                  <FieldLabel htmlFor="tour-exclusions">Not included</FieldLabel>
                  <Textarea id="tour-exclusions" rows={3} placeholder={'Flights\nLunch\nPersonal expenses'} value={extra.exclusions}
                    onChange={(e) => setExtra({ ...extra, exclusions: e.target.value })} />
                  <FieldDescription>One per line.</FieldDescription>
                </Field>
              </div>
              <Field className="mt-4">
                <FieldLabel htmlFor="tour-departures">Departures</FieldLabel>
                <Input id="tour-departures" placeholder="Every Friday from Islamabad; 5 June, 12 June" value={extra.departures}
                  onChange={(e) => setExtra({ ...extra, departures: e.target.value })} />
              </Field>
              <Field className="mt-4">
                <FieldLabel htmlFor="tour-assistant-notes">Anything else it should know</FieldLabel>
                <Textarea id="tour-assistant-notes" rows={3} placeholder="Child price 50% (5–10 years). Warm clothes needed even in June." value={extra.assistantNotes}
                  onChange={(e) => setExtra({ ...extra, assistantNotes: e.target.value })} />
              </Field>
            </details>
            {save.isError && !Object.keys(errors).length && (
              <Alert variant="destructive">
                <AlertDescription>{errorMessage(save.error)}</AlertDescription>
              </Alert>
            )}
          </FieldGroup>
        </form>
        </DialogBody>

        <DialogFooter>
          <Button variant="ghost" onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" form="tour-form" disabled={save.isPending}>
            <Save className="size-4" /> {save.isPending ? 'Saving…' : tour ? 'Save changes' : 'Save tour'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
