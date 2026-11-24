'use client';

import { Bot, BrainCircuit, Building2, MessageCircle, Palette, SlidersHorizontal, Sparkles, UserRound, Users } from 'lucide-react';
import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { Suspense } from 'react';
import { IconTile } from '@/components/ui/icon-tile';
import type { Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';

const SECTIONS: { href: string; label: string; icon: typeof Building2; tone: Tone }[] = [
  { href: '/settings/agency', label: 'Agency', icon: Building2, tone: 'teal' },
  { href: '/settings/brand', label: 'Brand kit', icon: Palette, tone: 'pink' },
  { href: '/settings/preferences', label: 'Preferences', icon: SlidersHorizontal, tone: 'violet' },
  { href: '/settings/samples', label: 'Sample posts', icon: Sparkles, tone: 'amber' },
  { href: '/settings/ai-model', label: 'AI model', icon: BrainCircuit, tone: 'coral' },
  { href: '/settings/whatsapp', label: 'WhatsApp', icon: MessageCircle, tone: 'emerald' },
  { href: '/settings/tools', label: 'Connected tools', icon: Bot, tone: 'violet' },
  { href: '/settings/team', label: 'Team', icon: Users, tone: 'orange' },
  { href: '/settings/account', label: 'Account', icon: UserRound, tone: 'sky' },
];

function Links({ pathname }: { pathname: string | null }) {
  return (
    <nav aria-label="Settings" className="flex gap-1 overflow-x-auto lg:flex-col">
      {SECTIONS.map(({ href, label, icon, tone }) => {
        const active = pathname === href;
        return (
          <Link
            key={href}
            href={href}
            aria-current={active ? 'page' : undefined}
            className={cn(
              'flex shrink-0 items-center gap-2.5 rounded-xl px-2 py-1.5 text-sm text-muted-foreground transition-colors hover:bg-muted hover:text-foreground',
              active && 'bg-card font-medium text-foreground shadow-xs ring-1 ring-border',
            )}
          >
            <IconTile icon={icon} tone={tone} size="sm" solid={active} /> {label}
          </Link>
        );
      })}
    </nav>
  );
}

function ActiveLinks() {
  return <Links pathname={usePathname()} />;
}

/** The pathname is request data, so the highlighted state streams in behind a boundary (Cache Components). */
export function SettingsNav() {
  return (
    <Suspense fallback={<Links pathname={null} />}>
      <ActiveLinks />
    </Suspense>
  );
}
