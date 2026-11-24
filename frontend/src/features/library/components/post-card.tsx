import { Sparkles } from 'lucide-react';
import Link from 'next/link';
import { ScoreRing } from '@/components/score-ring';
import { ToneBadge } from '@/components/tone-badge';
import { TONES } from '@/lib/tones';
import { MoveToFolderMenu } from '@/features/folders/components/folders';
import { cn } from '@/lib/utils';
import { headlinePublication, type Post } from '../types';
import { FORMAT_STYLE, FormatBadge, SourceBadge } from './post-badges';
import { PostMedia } from './post-media';
import { PublicationStatusBadge } from './publication-status-badge';

/** Library grid tile: format-colored accent, media preview, concept, score and latest publication state. */
export function PostCard({ post, canOrganize = false }: { post: Post; canOrganize?: boolean }) {
  const latest = headlinePublication(post.publications);

  // The folder menu sits beside the link, not inside it (a button inside a link is invalid).
  return (
    <div className="relative w-full">
    <Link href={`/library/${post.id}`} draggable={false} className="group block rounded-2xl focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:outline-none">
      <div className="overflow-hidden rounded-2xl border bg-card transition-all group-hover:-translate-y-0.5 group-hover:shadow-lg">
        <div className={cn('h-1', TONES[FORMAT_STYLE[post.format].tone].bar)} />
        <div className="relative">
          <PostMedia post={post} preview />
          <div className="absolute top-2 left-2 flex flex-wrap gap-1">
            <FormatBadge format={post.format} className="shadow-sm" />
            {post.isRecommended && (
              <ToneBadge tone="amber" icon={Sparkles} className="shadow-sm">
                AI pick
              </ToneBadge>
            )}
          </div>
          {!post.fromTool && <ScoreRing score={post.aiScore} size={34} className="absolute right-2 bottom-2 rounded-full bg-card/90 shadow-sm" />}
        </div>
        <div className="space-y-2 p-3">
          <p className="line-clamp-2 text-sm leading-snug font-medium">{post.headline}</p>
          <p className="truncate text-xs text-muted-foreground">{post.campaignTitle}</p>
          <div className="flex flex-wrap gap-1">
            <SourceBadge post={post} />
            {latest && <PublicationStatusBadge status={latest.status} />}
          </div>
        </div>
      </div>
    </Link>
    {canOrganize && (
      <div className="absolute top-3 right-2">
        <MoveToFolderMenu section="Posts" itemId={post.id} folderId={post.folderId} className="bg-card/90 shadow-sm hover:bg-card" />
      </div>
    )}
    </div>
  );
}
