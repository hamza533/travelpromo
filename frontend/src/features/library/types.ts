// Mirrors the API's PostDto / PublicationDto (camelCase JSON, enums as strings).

export type PostFormat = 'Reel' | 'ImagePost' | 'Carousel' | 'Story';
export type PostStatus = 'Draft' | 'Saved';
export type Concept = 'Adventure' | 'Luxury' | 'Value';
export type PublicationStatus = 'Scheduled' | 'Publishing' | 'Published' | 'PartiallyPublished' | 'Failed' | 'Cancelled';

export type PostAsset = { role: 'Video' | 'Image' | 'Thumbnail'; order: number; url: string };

export type Publication = {
  id: string;
  postId: string;
  metaAccountId: string;
  pageName: string;
  platforms: ('Facebook' | 'Instagram')[];
  createAd: boolean;
  dailyBudget: number | null;
  caption: string;
  scheduledForUtc: string;
  status: PublicationStatus;
  lastError: string | null;
  facebookPostId: string | null;
  instagramMediaId: string | null;
  metaAdId: string | null;
  createdAt: string;
  completedAt: string | null;
};

export type Post = {
  id: string;
  campaignId: string;
  campaignTitle: string;
  generationRound: number;
  format: PostFormat;
  concept: Concept;
  headline: string;
  caption: string;
  hashtags: string[];
  searchKeywords: string[];
  aiScore: number;
  aiRationale: string | null;
  durationSeconds: number | null;
  status: PostStatus;
  sizeBytes: number;
  createdAt: string;
  savedAt: string | null;
  isRecommended: boolean;
  assets: PostAsset[];
  publications: Publication[];
  /** Its folder in the Library (null = unfiled). */
  folderId: string | null;
  /** Written by a connected tool (e.g. "Claude") instead of the app's AI; null for AI drafts. */
  fromTool: string | null;
};

export const FORMAT_LABELS: Record<PostFormat, string> = {
  Reel: 'Reel',
  ImagePost: 'Image post',
  Carousel: 'Carousel',
  Story: 'Story',
};

/** CSS aspect ratio per format (9:16 for vertical video/stories, 4:5 for feed images). */
export const FORMAT_ASPECT: Record<PostFormat, string> = {
  Reel: 'aspect-[9/16]',
  Story: 'aspect-[9/16]',
  ImagePost: 'aspect-[4/5]',
  Carousel: 'aspect-[4/5]',
};

/** "#bali beach, #sunset" → ["bali", "beach", "sunset"] */
export const splitTags = (text: string) =>
  text
    .split(/[\s,]+/)
    .map((t) => t.replace(/^#+/, ''))
    .filter(Boolean);

export const joinTags = (tags: string[]) => tags.map((t) => `#${t}`).join(' ');

export const isActive = (p: Publication) => p.status === 'Scheduled' || p.status === 'Publishing';

/**
 * The one publication a card should summarize: something in flight (soonest first), else the most
 * recent real outcome, and a cancellation only when that's all there is.
 */
export function headlinePublication(publications: Publication[]): Publication | undefined {
  const byTime = [...publications].sort((a, b) => Date.parse(a.scheduledForUtc) - Date.parse(b.scheduledForUtc));
  return (
    byTime.find((p) => p.status === 'Publishing') ??
    byTime.find((p) => p.status === 'Scheduled') ??
    byTime.filter((p) => p.status !== 'Cancelled').at(-1) ??
    byTime.at(-1)
  );
}
