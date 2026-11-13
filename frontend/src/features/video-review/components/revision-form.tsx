'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { RefreshCcw } from 'lucide-react';
import { useForm } from 'react-hook-form';
import { toast } from 'sonner';
import { z } from 'zod';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldError } from '@/components/ui/field';
import { Textarea } from '@/components/ui/textarea';
import { errorMessage } from '@/lib/api-client';
import { useCampaignCommand } from '@/features/campaigns/api';

const schema = z.object({
  notes: z.string().trim().min(5, 'Tell us what to change.').max(2000, 'Keep it under 2000 characters.'),
});
type Values = z.infer<typeof schema>;

/**
 * Human-in-the-loop feedback: regenerates all three concepts with the notes applied.
 * `bare` drops the card chrome (used inside the studio's revision dialog).
 */
export function RevisionForm({ campaignId, bare = false, onSent }: { campaignId: string; bare?: boolean; onSent?: () => void }) {
  const revise = useCampaignCommand<Values>(campaignId, 'revisions');
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { notes: '' } });
  const error = form.formState.errors.notes;

  const onSubmit = form.handleSubmit((values) =>
    revise.mutate(values, {
      onSuccess: () => {
        form.reset();
        toast.success('Revision requested — new drafts are on their way.');
        onSent?.();
      },
      onError: (e) => toast.error(errorMessage(e)),
    }),
  );

  if (bare) {
    return (
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        <Field data-invalid={!!error}>
          <Textarea
            rows={5}
            aria-label="Revision notes"
            placeholder="Lead with the private villa, mention free airport transfer, use warmer sunset shots."
            aria-invalid={!!error}
            autoFocus
            {...form.register('notes')}
          />
          <FieldError errors={[error]} />
        </Field>
        <Button type="submit" className="w-full bg-violet-600 text-white hover:bg-violet-700" disabled={revise.isPending}>
          <RefreshCcw className="size-4" />
          {revise.isPending ? 'Sending…' : 'Regenerate with my notes'}
        </Button>
      </form>
    );
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Not quite right?</CardTitle>
        <CardDescription>Describe the changes; all three concepts are regenerated with your feedback.</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={onSubmit} noValidate className="flex flex-col gap-3 sm:flex-row sm:items-start">
          <Field data-invalid={!!error} className="flex-1">
            <Textarea
              rows={3}
              aria-label="Revision notes"
              placeholder="e.g. Lead with the private villa, mention free airport transfer, use warmer sunset shots."
              aria-invalid={!!error}
              {...form.register('notes')}
            />
            <FieldError errors={[error]} />
          </Field>
          <Button type="submit" variant="outline" disabled={revise.isPending}>
            <RefreshCcw className="size-4" />
            {revise.isPending ? 'Sending…' : 'Request revision'}
          </Button>
        </form>
      </CardContent>
    </Card>
  );
}
