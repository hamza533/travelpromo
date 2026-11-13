import type { PriceBasis } from './brand';
// Props contract for the TourPromo composition. The n8n "Assemble render jobs" node builds
// exactly this shape, the renderer adds `musicUrl`, and the brand-kit preview Player reuses it.

export type MediaAsset = {
  type: 'video' | 'image';
  url: string;
  width?: number;
  height?: number;
  durationSeconds?: number;
  credit?: string;
  sourceUrl?: string;
};

export type BrandKitProps = {
  agencyName: string;
  logoUrl: string | null;
  primaryColor: string;
  secondaryColor: string;
  accentColor: string;
  /** Google Fonts family name, loaded at runtime. */
  fontFamily: string;
  // Contact details from the agency profile, shown on the closing card when set.
  tagline?: string | null;
  contactPhone?: string | null;
  whatsAppNumber?: string | null;
  website?: string | null;
};

/** One carousel card: an opening cover, highlight cards, and a closing offer. */
export type CarouselSlide = { kind: 'cover' | 'highlight' | 'offer'; title: string; text?: string };

/** Props for the still formats (image post, carousel slide, story). Built by "Assemble render jobs". */
export type TourStillProps = {
  brandKit: BrandKitProps;
  destination: string;
  title: string;
  durationDays: number;
  priceFrom: number;
  currency: string;
  /** What the price covers (absent in older jobs = per person). */
  priceBasis?: PriceBasis;
  /** Main line on the image (image post / story). */
  headline: string;
  /** Up to three short selling points (image post). */
  bullets?: string[];
  callToAction: string;
  media: MediaAsset[];
  /** Carousel only: all slides, and which one this render is. */
  slides?: CarouselSlide[];
  slideIndex?: number;
};

export type TourPromoProps = {
  brandKit: BrandKitProps;
  destination: string;
  title: string;
  durationDays: number;
  priceFrom: number;
  currency: string;
  /** What the price covers (absent in older jobs = per person). */
  priceBasis?: PriceBasis;
  hook: string;
  /** Short animated caption lines, shown one per media scene. */
  captions: string[];
  callToAction: string;
  musicMood?: string;
  musicUrl?: string | null;
  targetDurationSeconds?: number;
  media: MediaAsset[];
};
