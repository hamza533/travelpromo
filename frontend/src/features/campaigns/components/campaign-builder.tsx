'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { ArrowLeft, ArrowRight, Check, Clapperboard, Lightbulb, Map as MapIcon, Package, Route, Sparkles, WandSparkles, type LucideIcon } from 'lucide-react';
import { formatBytes, StorageMeter } from '@/components/storage-meter';
import { Checkbox } from '@/components/ui/checkbox';
import { IconTile } from '@/components/ui/icon-tile';
import { TONES, type Tone } from '@/lib/tones';
import { useMedia } from '@/features/media-library/api';
import type { SourcingMode } from '@/features/media-library/types';
import { FormatPicker, Pane, SOURCES, SourcingPane, StudioFrame } from '@/features/studio/components/studio-panes';
import { MusicPane } from '@/features/music/components/music-pane';
import type { MusicMode } from '@/features/music/types';
import type { ReelStyle } from '../types';
import { StyleSamplesPane, type CampaignSamples } from '@/features/samples/components/style-samples-pane';
import { REEL_STYLES, ReelStylePane } from './reel-style-pane';
import { FORMAT_LABELS, type PostFormat } from '@/features/library/types';
import { toast } from 'sonner';
import { useTours } from '@/features/tours/api';
import { PriceBasisField } from '@/features/tours/components/price-basis-field';
import { formatTourPrice, type Tour } from '@/features/tours/types';
import { Skeleton } from '@/components/ui/skeleton';
import { useRouter, useSearchParams } from 'next/navigation';
import Link from 'next/link';
import { useEffect, useState } from 'react';
import { useForm, type FieldPath } from 'react-hook-form';
import { NativeSelect } from '@/components/native-select';
import { PageHeader } from '@/components/page-header';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { ApiError, applyFieldErrors, errorMessage, isStorageFull } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { useSettings } from '@/features/settings/api';
import { useCreateCampaign, useDraftTour } from '../api';
import { CAMPAIGN_FIELDS, campaignSchema, CURRENCIES, splitLines, type CampaignFormValues } from '../schemas';

const STEPS: { title: string; description: string; icon: LucideIcon; tone: Tone; fields: FieldPath<CampaignFormValues>[] }[] = [
  { title: 'Package', description: 'The basics shown on every video.', icon: Package, tone: 'violet', fields: ['title', 'destination', 'durationDays', 'priceFrom', 'currency', 'priceBasis'] },
  { title: 'Itinerary', description: 'What the AI writes the hooks and captions from.', icon: Route, tone: 'sky', fields: ['itinerary', 'highlights', 'targetAudience'] },
  { title: 'Review', description: 'Check everything, then generate the drafts.', icon: Sparkles, tone: 'coral', fields: [] },
];

/** Rough storage per post (mirrors the API's StorageEstimates); a round makes 3 concepts per format. */
const POST_ESTIMATE_BYTES: Record<PostFormat, number> = {
  Reel: 15 * 1024 ** 2,
  ImagePost: 600 * 1024,
  Carousel: 5 * 600 * 1024,
  Story: 600 * 1024,
};
const roundEstimate = (formats: PostFormat[]) => 3 * formats.reduce((sum, f) => sum + POST_ESTIMATE_BYTES[f], 0);

const tourValues = (tour: Tour): CampaignFormValues => ({
  title: tour.title,
  destination: tour.destination,
  durationDays: tour.durationDays,
  priceFrom: tour.priceFrom,
  currency: tour.currency,
  priceBasis: tour.priceBasis,
  itinerary: tour.itinerary,
  highlights: tour.highlights.join('\n'),
  targetAudience: tour.targetAudience ?? '',
});

/** Reads ?tour= and waits for that tour, so the form mounts already prefilled. */
export function CampaignBuilder() {
  const requested = useSearchParams().get('tour');
  const tours = useTours();
  if (requested && tours.isPending) return <Skeleton className="h-[36rem] w-full" />;
  const initialTour = requested ? (tours.data?.find((t) => t.id === requested) ?? null) : null;
  return <BuilderForm initialTour={initialTour} tours={tours.data ?? []} />;
}

function BuilderForm({ initialTour, tours }: { initialTour: Tour | null; tours: Tour[] }) {
  const router = useRouter();
  const create = useCreateCampaign();
  const [step, setStep] = useState(0);

  const form = useForm<CampaignFormValues>({
    resolver: zodResolver(campaignSchema),
    mode: 'onTouched',
    defaultValues: initialTour
      ? tourValues(initialTour)
      : {
          title: '',
          destination: '',
          durationDays: 7,
          priceFrom: undefined,
          currency: 'USD',
          priceBasis: 'PerPerson',
          itinerary: '',
          highlights: '',
          targetAudience: '',
        },
  });
  const { errors } = form.formState;

  // Pre-select the agency's default currency (Settings → Preferences) unless the user already picked one.
  const settings = useSettings().data;
  const defaultCurrency = settings?.preferences.defaultCurrency;
  // A saved tour brings its own currency.
  const startedFromTour = initialTour !== null;
  useEffect(() => {
    if (defaultCurrency && !startedFromTour && !form.getFieldState('currency').isDirty) form.setValue('currency', defaultCurrency);
  }, [defaultCurrency, form, startedFromTour]);

  // ── Tour catalog: start from a saved tour (?tour=… or the picker), or save this one as a new tour.
  const [tourId, setTourId] = useState<string | null>(initialTour?.id ?? null);
  const [saveAsTour, setSaveAsTour] = useState(true);
  const applyTour = (id: string | null) => {
    setTourId(id);
    const tour = tours.find((t) => t.id === id);
    if (tour) form.reset(tourValues(tour));
  };

  // ── Footage: Blend once the library has something in it, unless the user chose.
  const [chosenMode, setChosenMode] = useState<SourcingMode | null>(null);
  const [pinned, setPinned] = useState<string[]>([]);
  const library = useMedia({ readyOnly: true });
  const sourcingMode: SourcingMode = chosenMode ?? (library.data?.length ? 'HybridBlend' : 'StockOnly');

  // ── Formats: one post per format × concept.
  const [formats, setFormats] = useState<PostFormat[]>(['Reel']);
  // ── Music for the Reels: matched to each idea's mood unless the user picks a track or none.
  const [music, setMusic] = useState<{ mode: MusicMode; trackId: string | null }>({ mode: 'Auto', trackId: null });
  // ── Style samples uploaded just for this campaign (other formats use the agency's).
  const [samples, setSamples] = useState<CampaignSamples>({});
  // ── Reels: video clips by default; library media may come from one folder.
  const [reelStyle, setReelStyle] = useState<ReelStyle>('Videos');
  const [sourceFolderId, setSourceFolderId] = useState<string | null>(null);
  const postCount = formats.length * 3;

  // ── AI draft: free-text notes → form fields (the user reviews before generating).
  const draft = useDraftTour();
  const [notes, setNotes] = useState('');
  const onDraft = () =>
    draft.mutate(notes.trim(), {
      onSuccess: (d) => {
        setTourId(null);
        const current = form.getValues();
        form.reset({
          title: d.title ?? current.title,
          destination: d.destination ?? current.destination,
          durationDays: d.durationDays ?? current.durationDays,
          priceFrom: d.priceFrom ?? current.priceFrom,
          currency: d.currency && CURRENCIES.includes(d.currency) ? d.currency : current.currency,
          priceBasis: d.priceBasis ?? current.priceBasis,
          itinerary: d.itinerary ?? current.itinerary,
          highlights: d.highlights.length ? d.highlights.join('\n') : current.highlights,
          targetAudience: d.targetAudience ?? current.targetAudience,
        });
        toast.success(d.priceFrom ? 'Draft ready. Check the details, especially the price.' : 'Draft ready. No price was found in your notes; add it below.');
      },
      onError: (e) => toast.error(errorMessage(e)),
    });

  const goNext = async () => {
    if (await form.trigger(STEPS[step].fields, { shouldFocus: true })) setStep((s) => s + 1);
  };

  const onSubmit = form.handleSubmit((values) =>
    create.mutate(
      {
        ...values,
        highlights: splitLines(values.highlights),
        targetAudience: values.targetAudience || null,
        tourId,
        saveAsTour: tourId === null && saveAsTour,
        sourcingMode,
        pinnedMediaAssetIds: sourcingMode === 'StockOnly' || sourcingMode === 'AiGenerated' ? [] : pinned,
        formats,
        musicMode: formats.includes('Reel') ? music.mode : 'Auto',
        musicTrackId: formats.includes('Reel') && music.mode === 'Track' ? music.trackId : null,
        sampleIds: formats.map((f) => samples[f]).filter((id): id is string => !!id),
        reelStyle,
        sourceFolderId: sourcingMode === 'StockOnly' || sourcingMode === 'AiGenerated' ? null : sourceFolderId,
      },
      {
        onSuccess: (campaign) => router.push(`/create/${campaign.id}`),
        onError: (error) => {
          // Jump back to the first step that has a server-side field error.
          if (applyFieldErrors(error, form.setError, CAMPAIGN_FIELDS)) {
            const failed = STEPS.findIndex((s) => s.fields.some((f) => form.getFieldState(f).invalid));
            if (failed >= 0) setStep(failed);
          }
        },
      },
    ),
  );

  // The review step only renders after validation; nothing is editable there, so a snapshot is enough.
  const values = form.getValues();

  return (
    <>
      <PageHeader
        title="New campaign"
        description="Describe the tour once; we generate Adventure, Luxury and Value drafts."
        icon={Sparkles}
        tone="coral"
      />

      <StudioFrame
        left={
          <>
            <SourcingPane
              mode={sourcingMode}
              onChange={setChosenMode}
              pinned={pinned}
              onPinnedChange={setPinned}
              folderId={sourceFolderId}
              onFolderChange={setSourceFolderId}
            />
            {formats.includes('Reel') && <ReelStylePane value={reelStyle} onChange={setReelStyle} />}
            {formats.includes('Reel') && <MusicPane mode={music.mode} trackId={music.trackId} onChange={(mode, trackId) => setMusic({ mode, trackId })} />}
            <Pane title="Tips" icon={Lightbulb} tone="amber">
              <ul className="space-y-2 text-xs text-muted-foreground">
                <li>Concrete highlights (a sunrise trek, a private villa) make stronger hooks than adjectives.</li>
                <li>Only facts you enter appear in the videos — prices and inclusions are never invented.</li>
                <li>Not happy with the drafts? Request a revision with notes.</li>
              </ul>
            </Pane>
          </>
        }
        right={
          <>
            <Pane title="What you'll get" icon={Clapperboard} tone="violet">
              <FormatPicker value={formats} onChange={setFormats} />
              <ul className="mt-3 space-y-1.5 text-sm">
                {(['Adventure', 'Luxury', 'Value'] as const).map((concept, i) => (
                  <li key={concept} className="flex items-center gap-2">
                    <Check className={cn('size-4', TONES[(['orange', 'violet', 'emerald'] as const)[i]].text)} />
                    {concept}: {formats.map((f) => FORMAT_LABELS[f].toLowerCase()).join(', ')}
                  </li>
                ))}
              </ul>
              <p className="mt-3 text-xs text-muted-foreground">
                {postCount} drafts, about {formatBytes(roundEstimate(formats))} of storage per round.
              </p>
            </Pane>
            <StyleSamplesPane formats={formats} value={samples} onChange={setSamples} />
            {settings?.storage && (
              <div className="rounded-2xl border bg-card p-4">
                <StorageMeter usedBytes={settings.storage.usedBytes} quotaBytes={settings.storage.quotaBytes} />
              </div>
            )}
          </>
        }
        center={
      <form onSubmit={onSubmit} noValidate>
        <ol className="mb-4 flex flex-wrap items-center gap-2 text-sm" aria-label="Progress">
          {STEPS.map((s, i) => (
            <li key={s.title} className="flex items-center gap-2">
              <span aria-current={i === step ? 'step' : undefined} className={cn('transition-opacity', i > step && 'opacity-50')}>
                <IconTile icon={i < step ? Check : s.icon} tone={s.tone} size="md" solid={i <= step} />
              </span>
              <span className={cn(i === step ? 'font-medium' : 'text-muted-foreground')}>{s.title}</span>
              {i < STEPS.length - 1 && <span className={cn('mx-1 h-0.5 w-8 rounded-full', i < step ? TONES[s.tone].bar : 'bg-border')} />}
            </li>
          ))}
        </ol>
        <Card className="rounded-2xl">
          <CardHeader>
            <CardTitle>{STEPS[step].title}</CardTitle>
            <CardDescription>{STEPS[step].description}</CardDescription>
          </CardHeader>

          <CardContent>
            {step === 0 && (
              <FieldGroup>
                <Field className="rounded-xl bg-coral-50 p-3 dark:bg-coral-400/10">
                  <FieldLabel htmlFor="notes" className="flex items-center gap-1.5 text-coral-900 dark:text-coral-200">
                    <WandSparkles className="size-4" aria-hidden="true" /> Describe your tour, AI fills the form
                  </FieldLabel>
                  <Textarea
                    id="notes"
                    rows={3}
                    value={notes}
                    onChange={(e) => setNotes(e.target.value)}
                    placeholder="5 days in Hunza for couples, from 45,000 PKR. Day 1 Karimabad and Baltit Fort, day 2 Attabad Lake boating…"
                    className="bg-background"
                  />
                  <div className="flex flex-wrap items-center gap-2">
                    <Button type="button" variant="ai" size="sm" disabled={draft.isPending || notes.trim().length < 20} onClick={onDraft}>
                      <Sparkles className="size-3.5" /> {draft.isPending ? 'Drafting… (up to a minute)' : 'Draft with AI'}
                    </Button>
                    <FieldDescription>Paste notes, a brochure text or a WhatsApp message. You review everything before generating.</FieldDescription>
                  </div>
                </Field>
                {tours.length > 0 && (
                  <Field className="rounded-xl bg-violet-50 p-3 dark:bg-violet-400/10">
                    <FieldLabel htmlFor="tour" className="flex items-center gap-1.5 text-violet-900 dark:text-violet-200">
                      <MapIcon className="size-4" aria-hidden="true" /> Start from a saved tour
                    </FieldLabel>
                    <NativeSelect id="tour" value={tourId ?? ''} onChange={(e) => applyTour(e.target.value || null)}>
                      <option value="">New tour (fill in below)</option>
                      {tours.map((t) => (
                        <option key={t.id} value={t.id}>
                          {t.title} — {t.destination}
                        </option>
                      ))}
                    </NativeSelect>
                    <FieldDescription>Prefills the details; changes here only apply to this campaign.</FieldDescription>
                  </Field>
                )}
                <Field data-invalid={!!errors.title}>
                  <FieldLabel htmlFor="title">Package name</FieldLabel>
                  <Input id="title" placeholder="7 Days in Bali" aria-invalid={!!errors.title} {...form.register('title')} />
                  <FieldError errors={[errors.title]} />
                </Field>
                <Field data-invalid={!!errors.destination}>
                  <FieldLabel htmlFor="destination">Destination</FieldLabel>
                  <Input id="destination" placeholder="Bali, Indonesia" aria-invalid={!!errors.destination} {...form.register('destination')} />
                  <FieldError errors={[errors.destination]} />
                </Field>
                <div className="grid gap-4 sm:grid-cols-3">
                  <Field data-invalid={!!errors.durationDays}>
                    <FieldLabel htmlFor="durationDays">Days</FieldLabel>
                    <Input
                      id="durationDays"
                      type="number"
                      min={1}
                      max={60}
                      aria-invalid={!!errors.durationDays}
                      {...form.register('durationDays', { valueAsNumber: true })}
                    />
                    <FieldError errors={[errors.durationDays]} />
                  </Field>
                  <Field data-invalid={!!errors.priceFrom}>
                    <FieldLabel htmlFor="priceFrom">Price</FieldLabel>
                    <Input
                      id="priceFrom"
                      type="number"
                      min={0}
                      step="0.01"
                      placeholder="899"
                      aria-invalid={!!errors.priceFrom}
                      {...form.register('priceFrom', { valueAsNumber: true })}
                    />
                    <FieldError errors={[errors.priceFrom]} />
                  </Field>
                  <Field data-invalid={!!errors.currency}>
                    <FieldLabel htmlFor="currency">Currency</FieldLabel>
                    <NativeSelect id="currency" aria-invalid={!!errors.currency} {...form.register('currency')}>
                      {CURRENCIES.map((c) => (
                        <option key={c} value={c}>
                          {c}
                        </option>
                      ))}
                    </NativeSelect>
                    <FieldError errors={[errors.currency]} />
                  </Field>
                </div>
                <PriceBasisField control={form.control} idPrefix="campaign" />
              </FieldGroup>
            )}

            {step === 1 && (
              <FieldGroup>
                <Field data-invalid={!!errors.itinerary}>
                  <FieldLabel htmlFor="itinerary">Day-by-day itinerary</FieldLabel>
                  <Textarea
                    id="itinerary"
                    rows={9}
                    placeholder={'Day 1: Arrival in Seminyak, sunset at Tanah Lot.\nDay 2: Ubud rice terraces and monkey forest.\n…'}
                    aria-invalid={!!errors.itinerary}
                    {...form.register('itinerary')}
                  />
                  <FieldDescription>Only facts from here end up in the videos — the AI won’t invent prices or inclusions.</FieldDescription>
                  <FieldError errors={[errors.itinerary]} />
                </Field>

                <Field data-invalid={!!errors.highlights}>
                  <FieldLabel htmlFor="highlights">Highlights</FieldLabel>
                  <Textarea
                    id="highlights"
                    rows={4}
                    placeholder={'Sunrise volcano trek\nPrivate villa with pool\nNusa Penida day trip'}
                    aria-invalid={!!errors.highlights}
                    {...form.register('highlights')}
                  />
                  <FieldDescription>One per line, up to 10. These become on-screen captions.</FieldDescription>
                  <FieldError errors={[errors.highlights]} />
                </Field>

                <Field data-invalid={!!errors.targetAudience}>
                  <FieldLabel htmlFor="targetAudience">Target audience (optional)</FieldLabel>
                  <Input id="targetAudience" placeholder="Couples aged 25-40" {...form.register('targetAudience')} />
                  <FieldError errors={[errors.targetAudience]} />
                </Field>
              </FieldGroup>
            )}

            {step === 2 && (
              <dl className="grid gap-x-6 gap-y-4 text-sm sm:grid-cols-2">
                <div>
                  <dt className="text-muted-foreground">Package</dt>
                  <dd className="font-medium">{values.title}</dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">Destination</dt>
                  <dd className="font-medium">{values.destination}</dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">Duration</dt>
                  <dd className="font-medium">{values.durationDays} days</dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">Price</dt>
                  <dd className="font-medium">{formatTourPrice(values.priceFrom, values.currency, values.priceBasis)}</dd>
                </div>
                <div className="sm:col-span-2">
                  <dt className="text-muted-foreground">Highlights</dt>
                  <dd className="font-medium">{splitLines(values.highlights).join(' · ') || '—'}</dd>
                </div>
                <div className="sm:col-span-2">
                  <dt className="text-muted-foreground">Itinerary</dt>
                  <dd className="line-clamp-6 whitespace-pre-line">{values.itinerary}</dd>
                </div>
                <div className="sm:col-span-2">
                  <dt className="text-muted-foreground">Formats</dt>
                  <dd className="font-medium">
                    {formats.map((f) => FORMAT_LABELS[f]).join(' · ')} ({postCount} drafts)
                  </dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">Footage</dt>
                  <dd className="font-medium">
                    {SOURCES.find((s) => s.mode === sourcingMode)?.label}
                    {sourcingMode !== 'StockOnly' && sourcingMode !== 'AiGenerated' && pinned.length > 0 && ` · ${pinned.length} picked`}
                  </dd>
                </div>
                {formats.includes('Reel') && (
                  <div>
                    <dt className="text-muted-foreground">Music</dt>
                    <dd className="font-medium">{music.mode === 'Auto' ? 'Automatic' : music.mode === 'None' ? 'No music' : 'Your chosen track'}</dd>
                  </div>
                )}
                {formats.includes('Reel') && (
                  <div>
                    <dt className="text-muted-foreground">Reel footage</dt>
                    <dd className="font-medium">{REEL_STYLES.find((s) => s.style === reelStyle)?.label}</dd>
                  </div>
                )}
                <div>
                  <dt className="text-muted-foreground">Tour catalog</dt>
                  <dd>
                    {tourId ? (
                      <span className="font-medium">From a saved tour</span>
                    ) : (
                      <label className="flex items-center gap-2">
                        <Checkbox checked={saveAsTour} onCheckedChange={(c) => setSaveAsTour(c === true)} aria-label="Save to my tours" />
                        Save to my tours
                      </label>
                    )}
                  </dd>
                </div>
                {create.isError && (
                  <Alert variant="destructive" className="sm:col-span-2">
                    <AlertDescription>
                      {create.error instanceof ApiError && create.error.fieldErrors.sourcingMode?.[0]
                        ? create.error.fieldErrors.sourcingMode[0]
                        : errorMessage(create.error)}
                      {isStorageFull(create.error) && (
                        <>
                          {' '}
                          <Link href="/settings/agency" className="font-medium underline underline-offset-4">
                            See storage usage
                          </Link>
                        </>
                      )}
                    </AlertDescription>
                  </Alert>
                )}
              </dl>
            )}
          </CardContent>

          <CardFooter className="justify-between border-t">
            <Button type="button" variant="ghost" disabled={step === 0} onClick={() => setStep((s) => s - 1)}>
              <ArrowLeft className="size-4" /> Back
            </Button>
            {/* Distinct keys matter: if React reused one <button> and flipped type="button" to
                "submit" mid-click, the click on "Next" would also submit the form. */}
            {step < STEPS.length - 1 ? (
              <Button key="next" type="button" size="lg" onClick={goNext}>
                Next <ArrowRight className="size-4" />
              </Button>
            ) : (
              <Button key="submit" type="submit" variant="ai" size="lg" disabled={create.isPending}>
                <Sparkles className="size-4" />
                {create.isPending ? 'Starting…' : formats.length === 1 && formats[0] === 'Reel' ? 'Generate 3 videos' : `Generate ${postCount} drafts`}
              </Button>
            )}
          </CardFooter>
        </Card>
      </form>
        }
      />
    </>
  );
}
