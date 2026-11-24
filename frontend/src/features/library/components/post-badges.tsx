import { Bookmark, BookmarkCheck, Bot, Film, GalleryHorizontal, Image as ImageIcon, Smartphone, type LucideIcon } from 'lucide-react';
import { ToneBadge } from '@/components/tone-badge';
import type { Tone } from '@/lib/tones';
import { FORMAT_LABELS, type Concept, type Post, type PostFormat, type PostStatus } from '../types';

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

/** Where a post came from: its AI idea (Adventure, Luxury, Value) or the connected tool that wrote it. */
export function SourceBadge({ post, className }: { post: Pick<Post, 'concept' | 'fromTool'>; className?: string }) {
  return post.fromTool ? (
    <ToneBadge tone="coral" icon={Bot} className={className}>
      From {post.fromTool}
    </ToneBadge>
  ) : (
    <ConceptBadge concept={post.concept} className={className} />
  );
}
