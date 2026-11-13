import type { PostFormat } from '@/features/library/types';

export type SampleScope = 'Agency' | 'Campaign';
export type SampleStatus = 'Analyzing' | 'Ready' | 'Failed';

export type SamplePost = {
  id: string;
  scope: SampleScope;
  campaignId: string | null;
  format: PostFormat;
  files: { url: string; contentType: string }[];
  exampleCaption: string | null;
  status: SampleStatus;
  styleNotes: string | null;
  pace: 'Fast' | 'Medium' | 'Slow' | null;
  textDensity: 'Minimal' | 'Moderate' | 'Heavy' | null;
  musicMood: string | null;
  error: string | null;
  createdAt: string;
};

/** What each format's sample is, in plain words. */
export const SAMPLE_RULES: Record<PostFormat, { accept: string; min: number; max: number; hint: string; maxBytes: number }> = {
  Reel: { accept: 'video/mp4,video/quicktime,video/webm', min: 1, max: 1, hint: 'One video (MP4, MOV or WebM), up to 200 MB.', maxBytes: 200 * 1024 * 1024 },
  ImagePost: { accept: 'image/jpeg,image/png,image/webp', min: 1, max: 1, hint: 'One image (JPEG, PNG or WebP), up to 20 MB.', maxBytes: 20 * 1024 * 1024 },
  Carousel: { accept: 'image/jpeg,image/png,image/webp', min: 2, max: 5, hint: '2 to 5 images in slide order, up to 20 MB each.', maxBytes: 20 * 1024 * 1024 },
  Story: { accept: 'image/jpeg,image/png,image/webp', min: 1, max: 1, hint: 'One vertical image (JPEG, PNG or WebP), up to 20 MB.', maxBytes: 20 * 1024 * 1024 },
};
