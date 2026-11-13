// Mirrors the API's MediaAssetDto.
export type MediaAssetType = 'Photo' | 'Video';
export type MediaAssetStatus = 'Processing' | 'Ready' | 'Failed';

export type MediaAsset = {
  id: string;
  type: MediaAssetType;
  status: MediaAssetStatus;
  title: string;
  originalFileName: string;
  tags: string[];
  aiTags: string[];
  aiDescription: string | null;
  hasEmbedding: boolean;
  url: string;
  posterUrl: string | null;
  width: number | null;
  height: number | null;
  durationSeconds: number | null;
  sizeBytes: number;
  processingError: string | null;
  createdAt: string;
  /** Made by the AI video model, not uploaded. */
  isAiGenerated: boolean;
  folderId: string | null;
};

export type MediaTagCount = { tag: string; count: number };

export type SourcingMode = 'StockOnly' | 'UserOnly' | 'HybridBlend' | 'AiGenerated';

/** Accepted by the API (sniffed server-side; this is just the picker filter). */
export const ACCEPTED_MEDIA = 'image/jpeg,image/png,image/webp,video/mp4,video/quicktime,video/webm';
export const MAX_PHOTO_BYTES = 20 * 1024 * 1024;
export const MAX_VIDEO_BYTES = 500 * 1024 * 1024;

/** Thumbnail for grids: the poster for videos, the photo itself otherwise. */
export const thumbnailOf = (asset: MediaAsset) => (asset.type === 'Video' ? asset.posterUrl : asset.url);

export const orientationOf = (asset: MediaAsset): 'portrait' | 'landscape' | 'square' | null => {
  if (!asset.width || !asset.height) return null;
  if (asset.height > asset.width * 1.05) return 'portrait';
  if (asset.width > asset.height * 1.05) return 'landscape';
  return 'square';
};

export const formatDuration = (seconds: number) => `${Math.floor(seconds / 60)}:${String(Math.round(seconds % 60)).padStart(2, '0')}`;
