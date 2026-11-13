export type MusicMood = 'Upbeat' | 'Cinematic' | 'Chill' | 'Epic' | 'Romantic';

export const MUSIC_MOODS: MusicMood[] = ['Upbeat', 'Cinematic', 'Chill', 'Epic', 'Romantic'];

export type MusicTrack = {
  id: string;
  title: string;
  mood: MusicMood;
  url: string;
  sizeBytes: number;
  createdAt: string;
};

/** How a campaign's Reels get their soundtrack. */
export type MusicMode = 'Auto' | 'Track' | 'None';

export const MAX_MUSIC_BYTES = 15 * 1024 * 1024;
export const ACCEPTED_MUSIC = 'audio/mpeg,audio/mp4,audio/x-m4a,.mp3,.m4a';
