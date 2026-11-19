/** What the price covers: per person (the default) or the whole package. */
export type PriceBasis = 'PerPerson' | 'Total';

export const PRICE_BASIS_LABELS: Record<PriceBasis, string> = { PerPerson: 'Per person', Total: 'Total package' };

// Mirrors the API's TourDto.
export type Tour = {
  id: string;
  title: string;
  destination: string;
  durationDays: number;
  priceFrom: number;
  currency: string;
  priceBasis: PriceBasis;
  itinerary: string;
  highlights: string[];
  targetAudience: string | null;
  campaignCount: number;
  lastCampaignAt: string | null;
  createdAt: string;
  updatedAt: string;
  /** Its folder on the Tours page (null = unfiled). */
  folderId: string | null;
  /** Short code carried in WhatsApp chat links ("T1F150"). */
  refCode: string | null;
  /** Details the WhatsApp assistant may quote. */
  inclusions: string[];
  exclusions: string[];
  departures: string | null;
  assistantNotes: string | null;
};

export type TourRequest = Pick<Tour, 'title' | 'destination' | 'durationDays' | 'priceFrom' | 'currency' | 'priceBasis' | 'itinerary' | 'highlights' | 'targetAudience'> &
  Partial<Pick<Tour, 'inclusions' | 'exclusions' | 'departures' | 'assistantNotes'>>;

export const formatPrice = (amount: number, currency: string) => {
  try {
    return new Intl.NumberFormat(undefined, { style: 'currency', currency, maximumFractionDigits: 0 }).format(amount);
  } catch {
    return `${amount} ${currency}`;
  }
};

/** "from $899 / person" or "$1,800 total": the price as customers read it everywhere in the app. */
export const formatTourPrice = (amount: number, currency: string, basis: PriceBasis | null | undefined) =>
  basis === 'Total' ? `${formatPrice(amount, currency)} total` : `from ${formatPrice(amount, currency)} / person`;
