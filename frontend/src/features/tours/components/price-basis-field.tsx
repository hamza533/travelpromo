'use client';

import { Users, UsersRound } from 'lucide-react';
import { Controller, type Control } from 'react-hook-form';
import { Field, FieldDescription, FieldLabel } from '@/components/ui/field';
import { cn } from '@/lib/utils';
import type { CampaignFormValues } from '@/features/campaigns/schemas';
import { PRICE_BASIS_LABELS, type PriceBasis } from '../types';

const OPTIONS: { value: PriceBasis; icon: typeof Users; hint: string }[] = [
  { value: 'PerPerson', icon: Users, hint: 'Posts say “from $899 / person”' },
  { value: 'Total', icon: UsersRound, hint: 'Posts say “$1,800 total”' },
];

/** Per person vs whole package: a two-option toggle under the price (shared by tours and campaigns). */
export function PriceBasisField({ control, idPrefix }: { control: Control<CampaignFormValues>; idPrefix: string }) {
  return (
    <Controller
      control={control}
      name="priceBasis"
      render={({ field }) => (
        <Field>
          <FieldLabel id={`${idPrefix}-basis-label`}>The price is</FieldLabel>
          <div role="radiogroup" aria-labelledby={`${idPrefix}-basis-label`} className="grid grid-cols-2 gap-2">
            {OPTIONS.map(({ value, icon: Icon, hint }) => {
              const selected = field.value === value;
              return (
                <button
                  key={value}
                  type="button"
                  role="radio"
                  aria-checked={selected}
                  onClick={() => field.onChange(value)}
                  className={cn(
                    'flex items-start gap-2 rounded-xl border p-2.5 text-left transition-colors',
                    selected ? 'border-transparent bg-teal-100 text-teal-900 ring-2 ring-teal-500/60 dark:bg-teal-400/15 dark:text-teal-100' : 'hover:bg-muted',
                  )}
                >
                  <Icon className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
                  <span>
                    <span className="block text-sm font-medium">{PRICE_BASIS_LABELS[value]}</span>
                    <span className={cn('block text-xs', selected ? 'opacity-80' : 'text-muted-foreground')}>{hint}</span>
                  </span>
                </button>
              );
            })}
          </div>
          <FieldDescription>Every post states it, so customers know exactly what they pay.</FieldDescription>
        </Field>
      )}
    />
  );
}
