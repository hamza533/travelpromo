import type { ReactNode } from 'react';
import { CalendarDays, Plane, Send, Sparkles } from 'lucide-react';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { IconTile } from '@/components/ui/icon-tile';

const PERKS = [
  { icon: Sparkles, tone: 'coral', text: 'AI-written hooks and branded reels' },
  { icon: CalendarDays, tone: 'teal', text: 'Plan posts on a drag-and-drop calendar' },
  { icon: Send, tone: 'violet', text: 'Publish to Facebook and Instagram' },
] as const;

export function AuthCard({ title, description, children }: { title: string; description: string; children: ReactNode }) {
  return (
    <div className="relative flex flex-1 items-center justify-center overflow-hidden px-4 py-12">
      {/* Soft sunset/ocean wash behind the card. */}
      <div aria-hidden="true" className="pointer-events-none absolute inset-0 -z-10">
        <div className="absolute -top-24 -left-24 size-96 rounded-full bg-teal-400/20 blur-3xl" />
        <div className="absolute -right-24 -bottom-24 size-96 rounded-full bg-coral-400/20 blur-3xl" />
      </div>
      <div className="w-full max-w-md space-y-6">
        <div className="flex items-center justify-center gap-2.5 text-xl font-semibold tracking-tight">
          <span className="flex size-10 items-center justify-center rounded-xl bg-linear-to-br from-teal-500 to-coral-500 text-white shadow-md shadow-teal-500/30">
            <Plane className="size-5 -rotate-12" />
          </span>
          <span>
            Travel<span className="text-coral-500">Promo</span>
          </span>
        </div>
        <Card className="rounded-2xl shadow-lg shadow-black/5">
          <CardHeader>
            <CardTitle className="text-lg">{title}</CardTitle>
            <CardDescription>{description}</CardDescription>
          </CardHeader>
          <CardContent>{children}</CardContent>
        </Card>
        <ul className="space-y-2">
          {PERKS.map(({ icon, tone, text }) => (
            <li key={text} className="flex items-center gap-2.5 text-sm text-muted-foreground">
              <IconTile icon={icon} tone={tone} size="sm" />
              {text}
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}
