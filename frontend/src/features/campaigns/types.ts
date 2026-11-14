// Mirrors the API DTOs (camelCase JSON, enums as strings).
import type { Post, PostFormat } from '@/features/library/types';
import type { SourcingMode } from '@/features/media-library/types';
import type { MusicMode } from '@/features/music/types';
import type { PriceBasis } from '@/features/tours/types';

/** What a campaign's Reels are built from, stop by stop along the itinerary. */
export type ReelStyle = 'Videos' | 'BestMatch' | 'Photos';

export type CampaignStatus = 'Draft' | 'Generating' | 'AwaitingReview' | 'Revising' | 'Failed';

export type Campaign = {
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
  tourId: string | null;
  sourcingMode: SourcingMode;
  pinnedMediaAssetIds: string[];
  formats: PostFormat[];
  musicMode: MusicMode;
  musicTrackId: string | null;
  /** Samples uploaded just for this campaign (other formats used the agency's). */
  sampleIds: string[];
  reelStyle: ReelStyle;
  /** Media-library folder the campaign draws from (null = whole library). */
  sourceFolderId: string | null;
  status: CampaignStatus;
  generationRound: number;
  revisionCount: number;
  revisionNotes: string | null;
  lastError: string | null;
  createdAt: string;
  updatedAt: string;
  /** Posts of the current round (drafts and already-saved ones). */
  posts: Post[];
};

export type CampaignSummary = Pick<Campaign, 'id' | 'title' | 'destination' | 'status' | 'generationRound' | 'createdAt' | 'updatedAt'>;

export type CampaignStatusResponse = Pick<Campaign, 'id' | 'status' | 'generationRound' | 'lastError'>;

export type CreateCampaignRequest = {
  title: string;
  destination: string;
  durationDays: number;
  priceFrom: number;
  currency: string;
  priceBasis: PriceBasis;
  itinerary: string;
  highlights: string[];
  targetAudience: string | null;
  /** Started from a catalog tour (its details are still sent, possibly edited). */
  tourId: string | null;
  /** Without a tourId: also add these details to the tour catalog. */
  saveAsTour: boolean;
  sourcingMode: SourcingMode;
  pinnedMediaAssetIds: string[];
  formats: PostFormat[];
  musicMode: MusicMode;
  musicTrackId: string | null;
  sampleIds: string[];
  reelStyle: ReelStyle;
  sourceFolderId: string | null;
};

/** AI draft of tour details from free text (null = not found in the notes). */
export type TourDraft = {
  title: string | null;
  destination: string | null;
  durationDays: number | null;
  priceFrom: number | null;
  currency: string | null;
  priceBasis: PriceBasis | null;
  itinerary: string | null;
  highlights: string[];
  targetAudience: string | null;
};
