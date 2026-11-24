'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import {
  AlertTriangle,
  ArrowLeft,
  BookmarkCheck,
  ExternalLink,
  FileText,
  Layers,
  MapPin,
  RefreshCcw,
  RotateCcw,
  Save,
  Send,
  Sparkles,
  WandSparkles,
} from 'lucide-react';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import { toast } from 'sonner';
import { z } from 'zod';
import { ScoreRing } from '@/components/score-ring';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { Dialog, DialogBody, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Field, FieldError, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { Textarea } from '@/components/ui/textarea';
import { errorMessage, isStorageFull } from '@/lib/api-client';
import { TONES } from '@/lib/tones';
import { cn } from '@/lib/utils';
import { IN_PROGRESS, useCampaign, useCampaignCommand } from '@/features/campaigns/api';
import { StatusBadge } from '@/features/campaigns/components/status-badge';
import type { Campaign } from '@/features/campaigns/types';
import { useSavePosts, useUpdatePost } from '@/features/library/api';
import { CONCEPT_TONE, PostStatusBadge, SourceBadge } from '@/features/library/components/post-badges';
import { PostMedia } from '@/features/library/components/post-media';
import { PublicationStatusBadge } from '@/features/library/components/publication-status-badge';
import { PublishDialog } from '@/features/library/components/publish-dialog';
import { headlinePublication, joinTags, splitTags, type Post } from '@/features/library/types';
import { GenerationProgress } from '@/features/video-review/components/generation-progress';
import { MusicPane } from '@/features/music/components/music-pane';
import { ReelStylePane } from '@/features/campaigns/components/reel-style-pane';
import { CampaignSamplesPane } from '@/features/samples/components/style-samples-pane';
import { RevisionForm } from '@/features/video-review/components/revision-form';
import type { PostFormat } from '@/features/library/types';
import { usePermissions } from '@/features/team/api';
import { formatTourPrice } from '@/features/tours/types';
import { ALL_FORMATS, FormatTabs, Pane, SourcingPane, StudioFrame } from './studio-panes';
import { ShareToStatusButton, WhatsAppLinkButton } from '@/features/whatsapp/components/whatsapp-buttons';

/** The creative studio for one campaign: pick a draft, preview it, polish the copy, save or publish. */
export function StudioReview() {
  const { id } = useParams<{ id: string }>();
  const campaign = useCampaign(id);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [chosenFormat, setChosenFormat] = useState<PostFormat | null>(null);
  const [publishing, setPublishing] = useState<Post | null>(null);
  const [revising, setRevising] = useState(false);

  if (campaign.isPending) {
    return (
      <div className="grid gap-4 xl:grid-cols-[16rem_1fr_20rem]">
        <Skeleton className="h-96" />
        <Skeleton className="h-[36rem]" />
        <Skeleton className="h-96" />
      </div>
    );
  }
  if (campaign.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(campaign.error)}</AlertDescription>
      </Alert>
    );
  }

  const c = campaign.data;
  // Drafts arrive one at a time while the round renders (quick images first, videos last): show
  // each as soon as it's there instead of waiting for the whole round.
  const inProgress = IN_PROGRESS.includes(c.status);
  // Tabs: every requested format while rendering; afterwards the formats this round produced.
  const produced = ALL_FORMATS.filter((f) => c.posts.some((p) => p.format === f));
  const formats = inProgress ? ALL_FORMATS.filter((f) => c.formats.includes(f)) : produced.length ? produced : c.formats;
  const counts = Object.fromEntries(formats.map((f) => [f, c.posts.filter((p) => p.format === f).length]));
  const format = chosenFormat && formats.includes(chosenFormat) ? chosenFormat : (formats.find((f) => counts[f] > 0) ?? formats[0]);
  const posts = c.posts
    .filter((p) => p.format === format)
    .sort((a, b) => Number(b.isRecommended) - Number(a.isRecommended) || b.aiScore - a.aiScore);
  const selected = posts.find((p) => p.id === selectedId) ?? posts[0];
  const ready = (c.status === 'AwaitingReview' || inProgress) && selected !== undefined;
  const allDrafts = c.posts.filter((p) => p.status === 'Draft');
  const expected = c.formats.length * 3;

  return (
    <>
      <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
        <div className="space-y-1">
          <Link href="/create" className="inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground">
            <ArrowLeft className="size-4" /> All campaigns
          </Link>
          <h1 className="flex flex-wrap items-center gap-3 text-2xl font-semibold tracking-tight">
            {c.title} <StatusBadge status={c.status} />
          </h1>
        </div>
        <Link href="/create/new" className={buttonVariants({ variant: 'ai' })}>
          <Sparkles className="size-4" /> New campaign
        </Link>
      </div>

      <StudioFrame
        left={
          <>
            <BriefPane campaign={c} />
            {posts.length > 0 && <DraftsPane posts={posts} selectedId={selected?.id} onSelect={setSelectedId} />}
            <SourcingPane mode={c.sourcingMode} pinned={c.pinnedMediaAssetIds} folderId={c.sourceFolderId} />
            {c.formats.includes('Reel') && <ReelStylePane value={c.reelStyle} />}
            {c.formats.includes('Reel') && <MusicPane mode={c.musicMode} trackId={c.musicTrackId} />}
            <CampaignSamplesPane campaignId={c.id} hasOwn={c.sampleIds.length > 0} />
          </>
        }
        center={
          <section className="rounded-2xl border bg-card p-4 sm:p-6" aria-label="Preview">
            <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
              <FormatTabs formats={formats} active={format} counts={produced.length || inProgress ? counts : undefined} onChange={(f) => (setChosenFormat(f), setSelectedId(null))} />
              {ready && !inProgress && selected.isRecommended && (
                <ToneBadge tone="amber" icon={Sparkles}>
                  AI pick
                </ToneBadge>
              )}
            </div>
            {inProgress && (
              <div className={cn(c.posts.length > 0 && 'mb-5')}>
                <GenerationProgress startedAt={c.updatedAt} revising={c.status === 'Revising'} postCount={expected} readyCount={c.posts.length} />
              </div>
            )}
            {inProgress && c.posts.length > 0 && !selected && (
              <p className="py-16 text-center text-sm text-muted-foreground">These drafts are still being made. The ones in the other tabs are ready to look at.</p>
            )}
            {c.status === 'Failed' && <FailedPanel campaign={c} />}
            {ready && (
              <div className="flex flex-col items-center gap-5">
                <div
                  className={cn(
                    'w-full overflow-hidden rounded-2xl p-1',
                    // Feed formats (4:5) are wider than 9:16 ones; keep both a similar height.
                    selected.format === 'ImagePost' || selected.format === 'Carousel' ? 'max-w-[28rem]' : 'max-w-[22rem]',
                    TONES[CONCEPT_TONE[selected.concept]].bar,
                  )}
                >
                  <PostMedia key={selected.id} post={selected} className="rounded-xl" />
                </div>
                <ConceptSwitcher posts={posts} selectedId={selected.id} onSelect={setSelectedId} />
              </div>
            )}
          </section>
        }
        right={
          ready ? (
            <Inspector
              key={selected.id}
              post={selected}
              drafts={allDrafts}
              generating={inProgress}
              onPublish={setPublishing}
              onRevise={() => setRevising(true)}
            />
          ) : (
            <Pane title="Inspector" icon={FileText} tone="slate">
              <p className="text-sm text-muted-foreground">Drafts appear here once they’re ready to review.</p>
            </Pane>
          )
        }
      />

      <PublishDialog post={publishing} onClose={() => setPublishing(null)} />

      <Dialog open={revising} onOpenChange={setRevising}>
        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <RefreshCcw className="size-4 text-violet-500" /> Request a revision
            </DialogTitle>
            <DialogDescription>Describe what to change. All three concepts are regenerated with your notes; saved posts stay in your library.</DialogDescription>
          </DialogHeader>
          <DialogBody>
          <RevisionForm campaignId={c.id} bare onSent={() => setRevising(false)} />
          </DialogBody>
        </DialogContent>
      </Dialog>
    </>
  );
}

function BriefPane({ campaign: c }: { campaign: Campaign }) {
  return (
    <Pane title="Tour brief" icon={MapPin} tone="violet">
      <dl className="space-y-2 text-sm">
        <div>
          <dt className="text-xs text-muted-foreground">Destination</dt>
          <dd className="font-medium">{c.destination}</dd>
        </div>
        <div className="flex gap-6">
          <div>
            <dt className="text-xs text-muted-foreground">Days</dt>
            <dd className="font-medium">{c.durationDays}</dd>
          </div>
          <div>
            <dt className="text-xs text-muted-foreground">From</dt>
            <dd className="font-medium">{formatTourPrice(c.priceFrom, c.currency, c.priceBasis)}</dd>
          </div>
          <div>
            <dt className="text-xs text-muted-foreground">Round</dt>
            <dd className="font-medium">{c.generationRound}</dd>
          </div>
        </div>
        {c.highlights.length > 0 && (
          <div className="flex flex-wrap gap-1 pt-1">
            {c.highlights.slice(0, 5).map((h) => (
              <ToneBadge key={h} tone="violet" className="max-w-full truncate">
                {h}
              </ToneBadge>
            ))}
          </div>
        )}
        {c.revisionNotes && c.revisionCount > 0 && (
          <p className="rounded-lg bg-muted p-2 text-xs text-muted-foreground">
            Revised for: <span className="italic">“{c.revisionNotes}”</span>
          </p>
        )}
      </dl>
    </Pane>
  );
}

function DraftsPane({ posts, selectedId, onSelect }: { posts: Post[]; selectedId?: string; onSelect: (id: string) => void }) {
  return (
    <Pane title="Drafts" icon={Layers} tone="coral">
      <div className="space-y-1.5">
        {posts.map((post) => {
          // Reels have a thumbnail; image formats show their first image.
          const thumb = (post.assets.find((a) => a.role === 'Thumbnail') ?? [...post.assets].sort((a, b) => a.order - b.order).find((a) => a.role === 'Image'))?.url;
          const selected = post.id === selectedId;
          return (
            <button
              key={post.id}
              type="button"
              onClick={() => onSelect(post.id)}
              aria-pressed={selected}
              className={cn(
                'flex w-full items-center gap-2 rounded-xl p-1.5 text-left transition-colors hover:bg-muted',
                selected && cn('bg-muted ring-2', TONES[CONCEPT_TONE[post.concept]].ring),
              )}
            >
              <span className={cn('h-12 w-8 shrink-0 overflow-hidden rounded-md', TONES[CONCEPT_TONE[post.concept]].soft)}>
                {/* eslint-disable-next-line @next/next/no-img-element -- our own media host */}
                {thumb && <img src={thumb} alt="" className="size-full object-cover" />}
              </span>
              <span className="min-w-0 flex-1 space-y-1">
                <SourceBadge post={post} />
                {post.status === 'Saved' && (
                  <span className="flex items-center gap-1 text-[11px] text-teal-600 dark:text-teal-400">
                    <BookmarkCheck className="size-3" /> In library
                  </span>
                )}
              </span>
              {!post.fromTool && <ScoreRing score={post.aiScore} size={34} />}
            </button>
          );
        })}
      </div>
    </Pane>
  );
}

function ConceptSwitcher({ posts, selectedId, onSelect }: { posts: Post[]; selectedId: string; onSelect: (id: string) => void }) {
  return (
    <div className="flex flex-wrap justify-center gap-2" role="group" aria-label="Concept">
      {posts.map((post, index) => {
        const tone = TONES[CONCEPT_TONE[post.concept]];
        const selected = post.id === selectedId;
        return (
          <button
            key={post.id}
            type="button"
            aria-pressed={selected}
            onClick={() => onSelect(post.id)}
            className={cn('inline-flex items-center gap-2 rounded-full px-3 py-1.5 text-sm font-medium', selected ? tone.solid : tone.soft)}
          >
            {post.fromTool ? `Draft ${index + 1}` : post.concept}
            {!post.fromTool && (
              <span className={cn('rounded-full px-1.5 text-xs tabular-nums', selected ? 'bg-white/25' : 'bg-background/60')}>{Math.round(post.aiScore)}</span>
            )}
          </button>
        );
      })}
    </div>
  );
}

const copySchema = z.object({
  headline: z.string(),
  caption: z.string().max(2200, 'Instagram captions are limited to 2200 characters.'),
  hashtags: z.string().refine((t) => splitTags(t).length <= 30, 'At most 30 hashtags.'),
});
type CopyValues = z.infer<typeof copySchema>;

/** Right pane: score, copy editor and the action bar (Save, Save and publish, Request revision, Save all). */
/** While the round is still rendering, revisions and "Save all" wait until every draft is in. */
function Inspector({
  post,
  drafts,
  generating,
  onPublish,
  onRevise,
}: {
  post: Post;
  drafts: Post[];
  generating: boolean;
  onPublish: (post: Post) => void;
  onRevise: () => void;
}) {
  const update = useUpdatePost(post.id);
  const save = useSavePosts();
  const { canPublish } = usePermissions();
  const form = useForm<CopyValues>({
    resolver: zodResolver(copySchema),
    defaultValues: { headline: post.headline, caption: post.caption, hashtags: joinTags(post.hashtags) },
  });
  const { errors, isDirty } = form.formState;
  const [busy, setBusy] = useState<'save' | 'publish' | 'all' | null>(null);
  const saved = post.status === 'Saved';
  const latest = headlinePublication(post.publications);

  // A background refetch (polling) brings fresh server copy; keep the form in step unless the user is editing.
  useEffect(() => {
    if (!form.formState.isDirty) form.reset({ headline: post.headline, caption: post.caption, hashtags: joinTags(post.hashtags) });
  }, [post.headline, post.caption, post.hashtags, form]);

  /** Writes copy edits, then keeps the draft. Returns false if validation or a request failed. */
  const persist = async (): Promise<boolean> => {
    const valid = await form.trigger();
    if (!valid) return false;
    const values = form.getValues();
    try {
      if (isDirty) {
        await update.mutateAsync({ caption: values.caption, hashtags: splitTags(values.hashtags) });
        form.reset(values);
      }
      if (!saved) await save.mutateAsync([post.id]);
      return true;
    } catch (e) {
      toast.error(errorMessage(e));
      return false;
    }
  };

  const onSave = async () => {
    setBusy('save');
    const ok = await persist();
    setBusy(null);
    if (ok) toast.success(saved ? 'Changes saved.' : 'Saved to your library.');
  };

  const onSaveAndPublish = async () => {
    setBusy('publish');
    const ok = await persist();
    setBusy(null);
    if (ok) onPublish(post);
  };

  const onSaveAll = async () => {
    setBusy('all');
    const ok = await persist();
    if (ok) {
      const others = drafts.filter((d) => d.id !== post.id).map((d) => d.id);
      try {
        if (others.length) await save.mutateAsync(others);
        toast.success(`${others.length + (saved ? 0 : 1)} posts saved to your library.`);
      } catch (e) {
        toast.error(errorMessage(e));
      }
    }
    setBusy(null);
  };

  return (
    <>
      <Pane title="AI insight" icon={WandSparkles} tone="amber">
        <div className="flex items-start gap-3">
          {!post.fromTool && <ScoreRing score={post.aiScore} size={56} />}
          <div className="min-w-0 space-y-1.5">
            <div className="flex flex-wrap gap-1">
              <SourceBadge post={post} />
              <PostStatusBadge status={post.status} />
              {latest && <PublicationStatusBadge status={latest.status} />}
            </div>
            {post.aiRationale && <p className="text-xs text-muted-foreground italic">“{post.aiRationale}”</p>}
          </div>
        </div>
      </Pane>

      <Pane title="Copy" icon={FileText} tone="sky">
        <form className="space-y-3" noValidate onSubmit={(e) => (e.preventDefault(), void onSave())}>
          <Field>
            <FieldLabel htmlFor="headline" className="text-xs">
              On-screen hook
            </FieldLabel>
            <Input id="headline" readOnly className="bg-muted/50" {...form.register('headline')} title="Baked into the video; request a revision to change it." />
          </Field>
          <Field data-invalid={!!errors.caption}>
            <FieldLabel htmlFor="caption" className="text-xs">
              Caption
            </FieldLabel>
            <Textarea id="caption" rows={6} aria-invalid={!!errors.caption} {...form.register('caption')} />
            <FieldError errors={[errors.caption]} />
          </Field>
          <Field data-invalid={!!errors.hashtags}>
            <FieldLabel htmlFor="hashtags" className="text-xs">
              Hashtags
            </FieldLabel>
            <Input id="hashtags" className="text-sky-700 dark:text-sky-300" aria-invalid={!!errors.hashtags} {...form.register('hashtags')} />
            <FieldError errors={[errors.hashtags]} />
          </Field>
        </form>
      </Pane>

      <div className="space-y-2 rounded-2xl border bg-card p-3" role="group" aria-label="Actions">
        {saved && !isDirty ? (
          <div className="flex gap-2">
            <span className={cn(buttonVariants({ variant: 'soft', size: 'lg' }), 'pointer-events-none flex-1')}>
              <BookmarkCheck className="size-4" /> Saved
            </span>
            <Link href={`/library/${post.id}`} className={buttonVariants({ variant: 'outline', size: 'lg' })}>
              Open in library <ExternalLink className="size-3.5" />
            </Link>
          </div>
        ) : (
          <Button size="lg" className="w-full" disabled={busy !== null} onClick={onSave}>
            <Save className="size-4" /> {busy === 'save' ? 'Saving…' : saved ? 'Save changes' : 'Save'}
          </Button>
        )}
        {canPublish && (
          <Button size="lg" variant="ai" className="w-full" disabled={busy !== null} onClick={onSaveAndPublish}>
            <Send className="size-4" /> {busy === 'publish' ? 'Saving…' : saved ? 'Publish…' : 'Save and publish…'}
          </Button>
        )}
        <Button
          size="lg"
          variant="secondary"
          className="w-full bg-violet-100 text-violet-800 hover:bg-violet-200 dark:bg-violet-400/15 dark:text-violet-300 dark:hover:bg-violet-400/25"
          disabled={busy !== null || generating}
          title={generating ? 'Available once every draft is ready.' : undefined}
          onClick={onRevise}
        >
          <RefreshCcw className="size-4" /> Request revision
        </Button>
        {drafts.length > 1 && !generating && (
          <Button size="lg" variant="soft" className="w-full" disabled={busy !== null} onClick={onSaveAll}>
            <Layers className="size-4" /> {busy === 'all' ? 'Saving…' : `Save all ${drafts.length}`}
          </Button>
        )}
        <div className="flex flex-wrap gap-2 [&>button]:flex-1">
          <WhatsAppLinkButton kind="posts" id={post.id} size="sm" />
          <ShareToStatusButton post={post} size="sm" />
        </div>
      </div>
    </>
  );
}

function FailedPanel({ campaign }: { campaign: Campaign }) {
  const retry = useCampaignCommand<undefined>(campaign.id, 'retry');
  return (
    <Alert variant="destructive">
      <AlertTriangle className="size-4" />
      <AlertTitle>Generation failed</AlertTitle>
      <AlertDescription className="space-y-3">
        <p className="break-words">{campaign.lastError ?? 'Something stopped this run before it finished. Please try again.'}</p>
        <Button
          variant="outline"
          size="sm"
          disabled={retry.isPending}
          onClick={() =>
            retry.mutate(undefined, {
              onError: (e) => toast.error(isStorageFull(e) ? `${errorMessage(e)} Manage it in Settings → Agency.` : errorMessage(e)),
            })
          }
        >
          <RotateCcw className="size-4" /> {retry.isPending ? 'Retrying…' : 'Try again'}
        </Button>
      </AlertDescription>
    </Alert>
  );
}
