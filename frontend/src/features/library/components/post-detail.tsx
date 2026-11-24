'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { ArrowLeft, BookmarkPlus, Save, Send, Trash2 } from 'lucide-react';
import Link from 'next/link';
import { useParams, useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import { toast } from 'sonner';
import { z } from 'zod';
import { ScoreRing } from '@/components/score-ring';
import { formatBytes } from '@/components/storage-meter';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { Textarea } from '@/components/ui/textarea';
import { errorMessage } from '@/lib/api-client';
import { PostInsights } from '@/features/analytics/components/post-insights';
import { useSettings } from '@/features/settings/api';
import { usePermissions } from '@/features/team/api';
import { useDeletePost, usePost, useSavePosts, useUpdatePost } from '../api';
import { isActive, splitTags, type Post } from '../types';
import { TONES } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { FORMAT_STYLE, FormatBadge, PostStatusBadge, SourceBadge } from './post-badges';
import { PostMedia } from './post-media';
import { PublishDialog } from './publish-dialog';
import { PublicationRow } from './schedule-list';
import { ShareToStatusButton, WhatsAppLinkButton } from '@/features/whatsapp/components/whatsapp-buttons';

export function PostDetail() {
  const { id } = useParams<{ id: string }>();
  const post = usePost(id);
  const timeZone = useSettings().data?.preferences.timeZone ?? 'UTC';
  const [publishing, setPublishing] = useState<Post | null>(null);

  if (post.isPending) return <Skeleton className="h-[70vh] w-full" />;
  if (post.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(post.error)}</AlertDescription>
      </Alert>
    );
  }

  const p = post.data;
  return (
    <>
      <Link href="/library" className="mb-4 inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground">
        <ArrowLeft className="size-4" /> Library
      </Link>
      <div className="grid items-start gap-8 lg:grid-cols-[minmax(0,360px)_1fr]">
        <div className="space-y-3 lg:sticky lg:top-20">
          <div className={cn('overflow-hidden rounded-2xl p-1', TONES[FORMAT_STYLE[p.format].tone].bar)}>
            <PostMedia post={p} className="rounded-xl" />
          </div>
          <div className="flex flex-wrap items-center gap-2 text-sm text-muted-foreground">
            <FormatBadge format={p.format} />
            <SourceBadge post={p} />
            <PostStatusBadge status={p.status} />
            {p.durationSeconds && <span>· {p.durationSeconds}s</span>}
            {p.sizeBytes > 0 && <span>· {formatBytes(p.sizeBytes)}</span>}
          </div>
        </div>

        <div className="space-y-6">
          <div className="flex flex-wrap items-start justify-between gap-4">
            <div className="flex items-start gap-3">
            {!p.fromTool && <ScoreRing score={p.aiScore} size={48} title={p.aiRationale ?? undefined} />}
            <div className="space-y-1">
              <h1 className="text-xl font-semibold leading-snug">{p.headline}</h1>
              <p className="text-sm text-muted-foreground">
                From <Link href={`/create/${p.campaignId}`} className="font-medium text-primary underline-offset-4 hover:underline">{p.campaignTitle}</Link>
              </p>
            </div>
            </div>
            <PostActions post={p} onPublish={() => setPublishing(p)} />
          </div>

          {p.publications.some((pub) => pub.status === 'Published' || pub.status === 'PartiallyPublished') && <PostInsights postId={p.id} />}

          <CopyEditor post={p} />

          <Card>
            <CardHeader>
              <CardTitle>Publishing</CardTitle>
              <CardDescription>Every time this post was (or will be) published.</CardDescription>
            </CardHeader>
            <CardContent className="p-0">
              {p.publications.length === 0 ? (
                <p className="px-6 pb-6 text-sm text-muted-foreground">Not published yet.</p>
              ) : (
                <div className="divide-y border-t">
                  {p.publications.map((pub) => (
                    <PublicationRow key={pub.id} publication={pub} timeZone={timeZone} linkToPost={false} />
                  ))}
                </div>
              )}
            </CardContent>
          </Card>
        </div>
      </div>
      <PublishDialog post={publishing} onClose={() => setPublishing(null)} />
    </>
  );
}

function PostActions({ post, onPublish }: { post: Post; onPublish: () => void }) {
  const router = useRouter();
  const save = useSavePosts();
  const remove = useDeletePost();
  const { canEdit, canPublish } = usePermissions();
  const busy = post.publications.some((p) => p.status === 'Publishing');
  const scheduled = post.publications.filter(isActive).length;

  const onDelete = () => {
    const warning = scheduled > 0 ? `\n\n${scheduled} scheduled publication(s) will be cancelled.` : '';
    if (!window.confirm(`Delete this post and free its storage? Posts already live on Meta stay up.${warning}`)) return;
    remove.mutate(post.id, {
      onSuccess: () => {
        toast.success('Post deleted.');
        router.push('/library');
      },
      onError: (e) => toast.error(errorMessage(e)),
    });
  };

  return (
    <div className="flex flex-wrap gap-2">
      {post.status === 'Draft' && (
        <Button variant="soft" disabled={save.isPending} onClick={() => save.mutate([post.id], { onSuccess: () => toast.success('Saved to library.') })}>
          <BookmarkPlus className="size-4" /> Save to library
        </Button>
      )}
      {canPublish && (
        <Button variant="ai" onClick={onPublish}>
          <Send className="size-4" /> Publish…
        </Button>
      )}
      <WhatsAppLinkButton kind="posts" id={post.id} />
      <ShareToStatusButton post={post} />
      {canEdit && (
        <Button variant="destructive" disabled={remove.isPending || busy} onClick={onDelete} title={busy ? 'Wait until publishing finishes' : undefined}>
          <Trash2 className="size-4" /> Delete
        </Button>
      )}
    </div>
  );
}

const copySchema = z.object({
  caption: z.string().max(2200, 'Instagram captions are limited to 2200 characters.'),
  hashtags: z.string().refine((t) => splitTags(t).length <= 30, 'At most 30 hashtags.'),
});

function CopyEditor({ post }: { post: Post }) {
  const update = useUpdatePost(post.id);
  const form = useForm<z.infer<typeof copySchema>>({
    resolver: zodResolver(copySchema),
    defaultValues: { caption: post.caption, hashtags: post.hashtags.map((t) => `#${t}`).join(' ') },
  });
  const { errors, isDirty } = form.formState;

  useEffect(() => {
    form.reset({ caption: post.caption, hashtags: post.hashtags.map((t) => `#${t}`).join(' ') });
  }, [post.caption, post.hashtags, form]);

  const onSubmit = form.handleSubmit((values) =>
    update.mutate(
      { caption: values.caption, hashtags: splitTags(values.hashtags) },
      { onSuccess: () => toast.success('Caption saved.'), onError: (e) => toast.error(errorMessage(e)) },
    ),
  );

  return (
    <form onSubmit={onSubmit} noValidate>
      <Card>
        <CardHeader>
          <CardTitle>Caption</CardTitle>
          <CardDescription>
            {post.format === 'Story' ? 'Stories don’t show a caption.' : 'Used when you publish; you can still tweak it per publication.'}
          </CardDescription>
        </CardHeader>
        <CardContent>
          <FieldGroup>
            <Field data-invalid={!!errors.caption}>
              <FieldLabel htmlFor="caption">Text</FieldLabel>
              <Textarea id="caption" rows={5} aria-invalid={!!errors.caption} {...form.register('caption')} />
              <FieldError errors={[errors.caption]} />
            </Field>
            <Field data-invalid={!!errors.hashtags}>
              <FieldLabel htmlFor="hashtags">Hashtags</FieldLabel>
              <Input id="hashtags" aria-invalid={!!errors.hashtags} {...form.register('hashtags')} />
              <FieldDescription>Appended after the caption.</FieldDescription>
              <FieldError errors={[errors.hashtags]} />
            </Field>
            {post.aiRationale && <p className="text-sm italic text-muted-foreground">AI: “{post.aiRationale}”</p>}
            <Button type="submit" className="w-fit" disabled={update.isPending || !isDirty}>
              <Save className="size-4" /> {update.isPending ? 'Saving…' : 'Save caption'}
            </Button>
          </FieldGroup>
        </CardContent>
      </Card>
    </form>
  );
}
