'use client';

import { ChevronLeft, ChevronRight } from 'lucide-react';
import { useState } from 'react';
import { cn } from '@/lib/utils';
import { FORMAT_ASPECT, type Post } from '../types';

/**
 * The post's media at its native aspect ratio: a player for Reels, an image for image posts and
 * stories, a swipeable slide viewer for carousels. `preview` shows a still (poster/first slide)
 * for grids, where dozens of video players would be wasteful.
 */
export function PostMedia({ post, preview = false, className }: { post: Post; preview?: boolean; className?: string }) {
  const media = post.assets.filter((a) => a.role !== 'Thumbnail').sort((a, b) => a.order - b.order);
  const thumbnail = post.assets.find((a) => a.role === 'Thumbnail')?.url;
  const frame = cn('relative w-full overflow-hidden bg-black', FORMAT_ASPECT[post.format], className);

  if (post.format === 'Reel') {
    const video = media[0]?.url;
    if (preview) {
      return (
        <div className={frame}>
          {thumbnail ? (
            // Rendered thumbnails come from our own media host.
            // eslint-disable-next-line @next/next/no-img-element
            <img src={thumbnail} alt="" className="size-full object-cover" loading="lazy" />
          ) : (
            <video src={video} preload="metadata" muted playsInline className="size-full object-cover" />
          )}
        </div>
      );
    }
    return (
      <div className={frame}>
        <video src={video} poster={thumbnail} controls playsInline preload="metadata" className="size-full object-contain">
          <track kind="captions" />
        </video>
      </div>
    );
  }

  if (post.format === 'Carousel' && !preview) return <Carousel urls={media.map((m) => m.url)} className={frame} />;

  return (
    <div className={frame}>
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img src={media[0]?.url} alt={post.headline} className="size-full object-cover" loading={preview ? 'lazy' : 'eager'} />
      {post.format === 'Carousel' && (
        <span className="absolute top-2 right-2 rounded-full bg-black/60 px-2 py-0.5 text-xs text-white">1/{media.length}</span>
      )}
    </div>
  );
}

function Carousel({ urls, className }: { urls: string[]; className: string }) {
  const [index, setIndex] = useState(0);
  const go = (delta: number) => setIndex((i) => (i + delta + urls.length) % urls.length);

  return (
    <div className={className} role="region" aria-roledescription="carousel" aria-label="Slides">
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img src={urls[index]} alt={`Slide ${index + 1} of ${urls.length}`} className="size-full object-cover" />
      <button
        type="button"
        onClick={() => go(-1)}
        aria-label="Previous slide"
        className="absolute top-1/2 left-2 -translate-y-1/2 rounded-full bg-black/50 p-1.5 text-white hover:bg-black/70"
      >
        <ChevronLeft className="size-5" />
      </button>
      <button
        type="button"
        onClick={() => go(1)}
        aria-label="Next slide"
        className="absolute top-1/2 right-2 -translate-y-1/2 rounded-full bg-black/50 p-1.5 text-white hover:bg-black/70"
      >
        <ChevronRight className="size-5" />
      </button>
      <div className="absolute inset-x-0 bottom-2 flex justify-center gap-1.5">
        {urls.map((url, i) => (
          <button
            key={url}
            type="button"
            aria-label={`Go to slide ${i + 1}`}
            aria-current={i === index}
            onClick={() => setIndex(i)}
            className={cn('size-2 rounded-full bg-white/50', i === index && 'bg-white')}
          />
        ))}
      </div>
    </div>
  );
}
