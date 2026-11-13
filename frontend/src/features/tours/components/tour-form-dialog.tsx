'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { Save } from 'lucide-react';
import { useEffect } from 'react';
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

/** Create (tour = null) or edit a catalog tour. */
export function TourFormDialog({ open, tour, onClose }: { open: boolean; tour: Tour | null; onClose: () => void }) {
  const save = useSaveTour();
  const defaultCurrency = useSettings().data?.preferences.defaultCurrency ?? 'USD';
  const form = useForm<CampaignFormValues>({ resolver: zodResolver(campaignSchema), defaultValues: toValues(tour, defaultCurrency) });
  const { errors } = form.formState;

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
        body: { ...values, highlights: splitLines(values.highlights), targetAudience: values.targetAudience || null },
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
