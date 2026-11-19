'use client';

import {
  CalendarDays,
  ChartColumnBig,
  FolderOpen,
  Images,
  LogOut,
  Map as MapIcon,
  Megaphone,
  MessageCircle,
  Moon,
  Plane,
  Plug,
  Settings,
  Sparkles,
  Sun,
  type LucideIcon,
} from 'lucide-react';
import { useTheme } from 'next-themes';
import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { Suspense, type ReactNode } from 'react';
import { Button } from '@/components/ui/button';
import { IconTile } from '@/components/ui/icon-tile';
import { useLogout, useSession } from '@/features/auth/api';
import { useInboxSummary } from '@/features/inbox/api';
import { navigateAfterSessionChange } from '@/lib/api-client';
import type { Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';

/** `whatsApp`: shown only once a WhatsApp number is connected (or chats exist). */
type NavItem = { href: string; label: string; icon: LucideIcon; tone: Tone; soon?: boolean; whatsApp?: boolean };

const NAV: { title: string; items: NavItem[] }[] = [
  {
    title: 'Plan and create',
    items: [
      { href: '/calendar', label: 'Calendar', icon: CalendarDays, tone: 'teal' },
      { href: '/create', label: 'Create', icon: Sparkles, tone: 'coral' },
      { href: '/library', label: 'Library', icon: FolderOpen, tone: 'amber' },
    ],
  },
  {
    title: 'Assets',
    items: [
      { href: '/tours', label: 'Tours', icon: MapIcon, tone: 'violet' },
      { href: '/media', label: 'Media', icon: Images, tone: 'sky' },
    ],
  },
  {
    title: 'Grow',
    items: [
      { href: '/inbox', label: 'Inbox', icon: MessageCircle, tone: 'emerald', whatsApp: true },
      { href: '/ads', label: 'Ads', icon: Megaphone, tone: 'pink' },
      { href: '/analytics', label: 'Analytics', icon: ChartColumnBig, tone: 'emerald' },
    ],
  },
  {
    title: 'Workspace',
    items: [
      { href: '/integrations', label: 'Meta accounts', icon: Plug, tone: 'orange' },
      { href: '/settings', label: 'Settings', icon: Settings, tone: 'slate' },
    ],
  },
];

const ALL_ITEMS = NAV.flatMap((g) => g.items);

/** WhatsApp items appear once a number is connected (or chats exist); the Inbox shows its unread count. */
function useWhatsAppNav() {
  const summary = useInboxSummary().data;
  const show = !!summary && (summary.connected || summary.unread > 0 || summary.needsReply > 0);
  return { visible: (item: NavItem) => !item.whatsApp || show, badge: (item: NavItem) => (item.whatsApp && summary ? summary.unread : 0) };
}

const isActive = (pathname: string | null, href: string) => pathname !== null && (pathname === href || pathname.startsWith(`${href}/`));

function SidebarNav({ pathname }: { pathname: string | null }) {
  const whatsApp = useWhatsAppNav();
  return (
    <nav className="flex flex-1 flex-col gap-5 overflow-y-auto px-3 py-2" aria-label="Main">
      {NAV.map((group) => (
        <div key={group.title} className="space-y-1">
          <p className="px-2 text-[11px] font-semibold tracking-wide text-muted-foreground/80 uppercase">{group.title}</p>
          {group.items.filter(whatsApp.visible).map((item) => {
            const { href, label, icon, tone, soon } = item;
            const active = isActive(pathname, href);
            const badge = whatsApp.badge(item);
            return (
              <Link
                key={href}
                href={href}
                aria-current={active ? 'page' : undefined}
                className={cn(
                  'group flex items-center gap-3 rounded-xl px-2 py-1.5 text-sm text-sidebar-foreground/80 transition-colors hover:bg-sidebar-accent hover:text-sidebar-foreground',
                  active && 'bg-sidebar-accent font-medium text-sidebar-foreground',
                )}
              >
                <IconTile icon={icon} tone={tone} size="md" solid={active} className="transition-transform group-hover:scale-105" />
                <span className="flex-1">{label}</span>
                {soon && <span className="rounded-full bg-muted px-1.5 py-0.5 text-[10px] font-medium text-muted-foreground">Soon</span>}
                {badge > 0 && (
                  <span className="rounded-full bg-emerald-500 px-1.5 py-0.5 text-[10px] font-semibold text-white" aria-label={`${badge} unread`}>
                    {badge > 99 ? '99+' : badge}
                  </span>
                )}
              </Link>
            );
          })}
        </div>
      ))}
    </nav>
  );
}

function MobileNav({ pathname }: { pathname: string | null }) {
  const whatsApp = useWhatsAppNav();
  return (
    <nav className="flex gap-1 overflow-x-auto px-3 pb-2" aria-label="Main">
      {ALL_ITEMS.filter(whatsApp.visible).map(({ href, label, icon, tone }) => {
        const active = isActive(pathname, href);
        return (
          <Link
            key={href}
            href={href}
            aria-current={active ? 'page' : undefined}
            className={cn(
              'flex shrink-0 items-center gap-2 rounded-full py-1 pr-3 pl-1 text-sm text-muted-foreground',
              active && 'bg-sidebar-accent font-medium text-foreground',
            )}
          >
            <IconTile icon={icon} tone={tone} size="sm" solid={active} className="rounded-full" />
            {label}
          </Link>
        );
      })}
    </nav>
  );
}

/** The pathname is request data on dynamic routes, so the active-state nav streams in behind a boundary. */
function ActiveSidebarNav() {
  return <SidebarNav pathname={usePathname()} />;
}
function ActiveMobileNav() {
  return <MobileNav pathname={usePathname()} />;
}

function BrandMark({ compact = false }: { compact?: boolean }) {
  return (
    <Link href="/calendar" className="flex items-center gap-2.5 font-semibold tracking-tight">
      <span className="flex size-9 items-center justify-center rounded-xl bg-linear-to-br from-teal-500 to-coral-500 text-white shadow-sm shadow-teal-500/30">
        <Plane className="size-5 -rotate-12" />
      </span>
      {!compact && (
        <span className="text-base">
          Travel<span className="text-coral-500">Promo</span>
        </span>
      )}
    </Link>
  );
}

function ThemeToggle() {
  const { resolvedTheme, setTheme } = useTheme();
  // Both icons render and CSS picks one, so server and client markup always match.
  return (
    <Button variant="ghost" size="icon-sm" aria-label="Toggle dark mode" onClick={() => setTheme(resolvedTheme === 'dark' ? 'light' : 'dark')}>
      <Sun className="hidden size-4 text-amber-400 dark:block" />
      <Moon className="size-4 text-violet-500 dark:hidden" />
    </Button>
  );
}

function SignOutButton({ withLabel }: { withLabel?: boolean }) {
  const logout = useLogout();
  return (
    <Button
      variant="ghost"
      size={withLabel ? 'sm' : 'icon-sm'}
      aria-label="Sign out"
      disabled={logout.isPending}
      onClick={() => logout.mutate(undefined, { onSuccess: () => navigateAfterSessionChange('/login') })}
    >
      <LogOut className="size-4" />
      {withLabel && 'Sign out'}
    </Button>
  );
}

export function AppShell({ children }: { children: ReactNode }) {
  const session = useSession();
  const email = session.data?.email;

  return (
    <div className="flex min-h-full flex-1">
      <aside className="sticky top-0 hidden h-svh w-64 shrink-0 flex-col border-r bg-sidebar lg:flex">
        <div className="px-5 pt-5 pb-4">
          <BrandMark />
        </div>
        <Suspense fallback={<SidebarNav pathname={null} />}>
          <ActiveSidebarNav />
        </Suspense>
        <div className="m-3 flex items-center gap-2 rounded-xl border bg-card p-2">
          <span className="flex size-8 shrink-0 items-center justify-center rounded-full bg-linear-to-br from-violet-500 to-sky-500 text-xs font-semibold text-white uppercase">
            {email?.[0] ?? '·'}
          </span>
          <span className="min-w-0 flex-1 truncate text-xs text-muted-foreground" title={email}>
            {email ?? 'Signed in'}
          </span>
          <ThemeToggle />
          <SignOutButton />
        </div>
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-30 border-b bg-background/90 backdrop-blur lg:hidden">
          <div className="flex h-14 items-center justify-between px-4">
            <BrandMark />
            <div className="flex items-center gap-1">
              <ThemeToggle />
              <SignOutButton />
            </div>
          </div>
          <Suspense fallback={<MobileNav pathname={null} />}>
            <ActiveMobileNav />
          </Suspense>
        </header>
        <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">{children}</main>
      </div>
    </div>
  );
}
