import { Bookmark, BookmarkCheck, Film, GalleryHorizontal, Image as ImageIcon, Smartphone, type LucideIcon } from 'lucide-react';
import { ToneBadge } from '@/components/tone-badge';
import type { Tone } from '@/lib/tones';
import { FORMAT_LABELS, type Concept, type PostFormat, type PostStatus } from '../types';

export const FORMAT_STYLE: Record<PostFormat, { tone: Tone; icon: LucideIcon }> = {
  Reel: { tone: 'violet', icon: Film },
  ImagePost: { tone: 'sky', icon: ImageIcon },
  Carousel: { tone: 'amber', icon: GalleryHorizontal },
  Story: { tone: 'pink', icon: Smartphone },
};

export const CONCEPT_TONE: Record<Concept, Tone> = {
  Adventure: 'orange',
  Luxury: 'violet',
  Value: 'emerald',
};

export function FormatBadge({ format, className }: { format: PostFormat; className?: string }) {
  const { tone, icon } = FORMAT_STYLE[format];
  return (
    <ToneBadge tone={tone} icon={icon} className={className}>
      {FORMAT_LABELS[format]}
    </ToneBadge>
  );
}

export function ConceptBadge({ concept, className }: { concept: Concept; className?: string }) {
  return (
    <ToneBadge tone={CONCEPT_TONE[concept]} className={className}>
      {concept}
    </ToneBadge>
  );
}

export function PostStatusBadge({ status, className }: { status: PostStatus; className?: string }) {
  return status === 'Saved' ? (
    <ToneBadge tone="teal" icon={BookmarkCheck} className={className}>
      Saved
    </ToneBadge>
  ) : (
    <ToneBadge tone="gray" icon={Bookmark} className={className}>
      Draft
    </ToneBadge>
  );
}
