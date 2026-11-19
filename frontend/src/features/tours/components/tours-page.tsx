'use client';

import { WhatsAppLinkButton } from '@/features/whatsapp/components/whatsapp-buttons';
import { CalendarRange, Clapperboard, Map as MapIcon, MapPin, Pencil, Plus, Search, Sparkles, Trash2, Wallet } from 'lucide-react';
import Link from 'next/link';
import { useDeferredValue, useState } from 'react';
import { toast } from 'sonner';
import { EmptyState } from '@/components/empty-state';
import { PageHeader } from '@/components/page-header';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { DraggableItem, FolderBar, FolderDnd, MoveToFolderMenu, useFolderFilter } from '@/features/folders/components/folders';
import { usePermissions } from '@/features/team/api';
import { useDeleteTour, useTours } from '../api';
import { formatTourPrice, type Tour } from '../types';
import { TourFormDialog } from './tour-form-dialog';

export function ToursPage() {
  const [search, setSearch] = useState('');
  const [folder, setFolder] = useFolderFilter();
  const { canEdit } = usePermissions();
  const tours = useTours(useDeferredValue(search.trim()) || undefined, folder);
  const [editing, setEditing] = useState<{ tour: Tour | null } | null>(null);

  return (
    <>
      <PageHeader
        title="Tours"
        description="Your tour packages, ready to turn into fresh content any time."
        icon={MapIcon}
        tone="violet"
        actions={
          <Button size="lg" className="bg-violet-600 text-white hover:bg-violet-700" onClick={() => setEditing({ tour: null })}>
            <Plus className="size-4" /> New tour
          </Button>
        }
      />

      <FolderDnd section="Tours" enabled={canEdit}>
      <FolderBar section="Tours" value={folder} onChange={setFolder} canEdit={canEdit} />

      <div className="relative mb-6 max-w-sm">
        <Search className="absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
        <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Search by name or destination" aria-label="Search tours" className="pl-9" />
      </div>

      {tours.isPending && (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {Array.from({ length: 3 }, (_, i) => (
            <Skeleton key={i} className="h-52 rounded-2xl" />
          ))}
        </div>
      )}
      {tours.isError && (
        <Alert variant="destructive">
          <AlertDescription>{errorMessage(tours.error)}</AlertDescription>
        </Alert>
      )}
      {tours.data?.length === 0 && (
        <EmptyState
          icon={MapIcon}
          tone="violet"
          title={search ? 'No tours match your search' : folder ? 'No tours in this folder yet' : 'Add your first tour'}
          description="Save a package once (itinerary, price, highlights) and generate posts from it whenever you like."
          action={
            !search && !folder && (
              <Button className="bg-violet-600 text-white hover:bg-violet-700" onClick={() => setEditing({ tour: null })}>
                <Plus className="size-4" /> New tour
              </Button>
            )
          }
        />
      )}
      {!!tours.data?.length && (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {tours.data.map((tour) => (
            <DraggableItem key={tour.id} id={tour.id} label={tour.title} folderId={tour.folderId} enabled={canEdit} className="flex">
              <TourCard tour={tour} canEdit={canEdit} onEdit={() => setEditing({ tour })} />
            </DraggableItem>
          ))}
        </div>
      )}
      </FolderDnd>

      <TourFormDialog open={editing !== null} tour={editing?.tour ?? null} onClose={() => setEditing(null)} />
    </>
  );
}

function TourCard({ tour, canEdit, onEdit }: { tour: Tour; canEdit: boolean; onEdit: () => void }) {
  const remove = useDeleteTour();

  const onDelete = () => {
    if (!window.confirm(`Remove “${tour.title}” from your tours? Campaigns and posts made from it stay.`)) return;
    remove.mutate(tour.id, { onSuccess: () => toast.success('Tour removed.'), onError: (e) => toast.error(errorMessage(e)) });
  };

  return (
    <article className="flex w-full flex-col overflow-hidden rounded-2xl border bg-card transition-shadow hover:shadow-md">
      <div className="h-1.5 bg-linear-to-r from-violet-500 to-sky-400" />
      <div className="flex flex-1 flex-col gap-3 p-4">
        <div>
          <h2 className="font-semibold leading-snug">{tour.title}</h2>
          <p className="flex items-center gap-1 text-sm text-muted-foreground">
            <MapPin className="size-3.5 text-violet-500" aria-hidden="true" /> {tour.destination}
          </p>
        </div>
        <div className="flex flex-wrap gap-1.5">
          <ToneBadge tone="sky" icon={CalendarRange}>
            {tour.durationDays} {tour.durationDays === 1 ? 'day' : 'days'}
          </ToneBadge>
          <ToneBadge tone="emerald" icon={Wallet}>
            {formatTourPrice(tour.priceFrom, tour.currency, tour.priceBasis)}
          </ToneBadge>
          <ToneBadge tone={tour.campaignCount ? 'coral' : 'gray'} icon={Clapperboard}>
            {tour.campaignCount} {tour.campaignCount === 1 ? 'campaign' : 'campaigns'}
          </ToneBadge>
        </div>
        {tour.highlights.length > 0 && (
          <ul className="line-clamp-2 text-xs text-muted-foreground">
            {tour.highlights.slice(0, 4).join(' · ')}
          </ul>
        )}
        <div className="mt-auto flex flex-wrap gap-2 pt-1">
          <Link href={`/create/new?tour=${tour.id}`} className={buttonVariants({ variant: 'ai', size: 'sm' })}>
            <Sparkles className="size-3.5" /> Create content
          </Link>
          <Button variant="soft" size="sm" onClick={onEdit}>
            <Pencil className="size-3.5" /> Edit
          </Button>
          <WhatsAppLinkButton kind="tours" id={tour.id} size="sm" variant="soft" />
          {canEdit && <MoveToFolderMenu section="Tours" itemId={tour.id} folderId={tour.folderId} className="ml-auto text-muted-foreground" />}
          <Button variant="ghost" size="icon-sm" aria-label={`Delete ${tour.title}`} className={cn('text-muted-foreground hover:text-destructive', !canEdit && 'ml-auto')} disabled={remove.isPending} onClick={onDelete}>
            <Trash2 className="size-4" />
          </Button>
        </div>
      </div>
    </article>
  );
}
