import { z } from 'zod';

export const splitLines = (text: string) =>
  text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean);

// Mirrors CreateCampaignValidator on the API so most mistakes are caught before submitting.
export const campaignSchema = z.object({
  title: z.string().trim().min(1, 'Give the package a name.').max(200),
  destination: z.string().trim().min(1, 'Where does the tour go?').max(200),
  durationDays: z
    .number({ error: 'Enter the number of days.' })
    .int('Use whole days.')
    .min(1, 'At least 1 day.')
    .max(60, 'At most 60 days.'),
  priceFrom: z
    .number({ error: 'Enter the starting price.' })
    .positive('The price must be above 0.')
    .multipleOf(0.01, 'At most 2 decimals.'),
  currency: z.string().regex(/^[A-Z]{3}$/, 'Pick a currency.'),
  priceBasis: z.enum(['PerPerson', 'Total']),
  itinerary: z.string().trim().min(20, 'Add the day-by-day plan (at least a few lines).').max(20_000),
  // One highlight per line in a textarea.
  highlights: z
    .string()
    .refine((text) => splitLines(text).length <= 10, 'At most 10 highlights.')
    .refine((text) => splitLines(text).every((line) => line.length <= 200), 'Keep each highlight under 200 characters.'),
  targetAudience: z.string().trim().max(500),
});

export type CampaignFormValues = z.infer<typeof campaignSchema>;

export const CAMPAIGN_FIELDS = [
  'title',
  'destination',
  'durationDays',
  'priceFrom',
  'currency',
  'priceBasis',
  'itinerary',
  'highlights',
  'targetAudience',
] as const satisfies readonly (keyof CampaignFormValues)[];

export const CURRENCIES = ['USD', 'EUR', 'GBP', 'AED', 'AUD', 'CAD', 'INR', 'PKR', 'SAR', 'SGD', 'THB', 'IDR', 'JPY', 'MYR', 'TRY'];
