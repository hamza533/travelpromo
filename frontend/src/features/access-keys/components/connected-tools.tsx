'use client';

import { Bot, CalendarClock, Check, Copy, FolderOpen, History, KeyRound, PencilLine, Plug, Send, ShieldCheck, Trash2, type LucideIcon } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { toast } from 'sonner';
import { EmptyState } from '@/components/empty-state';
import { NativeSelect } from '@/components/native-select';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Checkbox } from '@/components/ui/checkbox';
import { Field, FieldDescription, FieldLabel } from '@/components/ui/field';
import { IconTile } from '@/components/ui/icon-tile';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { Textarea } from '@/components/ui/textarea';
import { errorMessage } from '@/lib/api-client';
import type { Tone } from '@/lib/tones';
import { cn } from '@/lib/utils';
import {
  useAccessKeyActivity,
  useAccessKeys,
  useCreateAccessKey,
  useRevokeAccessKey,
  type AccessKey,
  type AccessKeys,
  type CreatedAccessKey,
} from '../api';

const dateTime = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });
const date = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' });

export function ConnectedTools() {
  const keys = useAccessKeys();
  const [created, setCreated] = useState<CreatedAccessKey | null>(null);

  if (keys.isPending) return <Skeleton className="h-96 w-full" />;
  if (keys.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(keys.error)}</AlertDescription>
      </Alert>
    );
  }

  return (
    <div className="space-y-6">
      <Intro />
      <CreateKeyCard info={keys.data} onCreated={setCreated} />
      <SetupCard apiUrl={keys.data.apiUrl} created={created} />
      <KeyList keys={keys.data.keys} />
      <ActivityCard />
    </div>
  );
}

function Intro() {
  const steps: { icon: LucideIcon; tone: Tone; title: string; text: string }[] = [
    { icon: KeyRound, tone: 'violet', title: 'Create an access key', text: 'One per assistant or computer, so you can switch each off on its own.' },
    { icon: Plug, tone: 'sky', title: 'Add TravelPromo to the assistant', text: 'Paste the ready-made setup for Claude, Cursor, Codex or Antigravity below.' },
    { icon: Bot, tone: 'coral', title: 'Ask for posts', text: '“Use the photos in my Hunza folder to make three Reels for the spring tour.”' },
  ];
  return (
    <Card className="border-violet-200 bg-linear-to-br from-violet-50 to-sky-50 dark:border-violet-400/30 dark:from-violet-400/10 dark:to-sky-400/10">
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <Bot className="size-4 text-violet-500" /> Connect Claude, Cursor, Codex or Antigravity
        </CardTitle>
        <CardDescription>
          Let an AI assistant on your computer make drafts for you: it can read your tours and media library, look at photos and videos
          in folders you choose on your computer, upload them, and write posts. Everything it makes lands in the studio as drafts for your
          team to review.
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-3 xl:grid-cols-3">
        {steps.map((s, i) => (
          <div key={s.title} className="flex gap-3 rounded-xl bg-card/80 p-3 ring-1 ring-border">
            <IconTile icon={s.icon} tone={s.tone} size="sm" />
            <div className="space-y-0.5">
              <p className="text-sm font-medium">
                {i + 1}. {s.title}
              </p>
              <p className="text-xs text-muted-foreground">{s.text}</p>
            </div>
          </div>
        ))}
      </CardContent>
    </Card>
  );
}

const EXPIRY_OPTIONS: { value: string; label: string }[] = [
  { value: '', label: 'Never' },
  { value: '30', label: 'In 30 days' },
  { value: '90', label: 'In 90 days' },
  { value: '365', label: 'In a year' },
];

function CreateKeyCard({ info, onCreated }: { info: AccessKeys; onCreated: (created: CreatedAccessKey) => void }) {
  const create = useCreateAccessKey();
  const [name, setName] = useState('');
  const [drafts, setDrafts] = useState(info.canCreateDrafts);
  const [schedule, setSchedule] = useState(false);
  const [publish, setPublish] = useState(false);
  const [expires, setExpires] = useState('');

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    create.mutate(
      { name: name.trim(), createDrafts: drafts, schedule, publish, expiresInDays: expires ? Number(expires) : null },
      {
        onSuccess: (result) => {
          onCreated(result);
          setName('');
          toast.success('Access key created. Copy it now: it’s shown only once.');
        },
        onError: (err) => toast.error(errorMessage(err)),
      },
    );
  };

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <KeyRound className="size-4 text-violet-500" /> New access key
        </CardTitle>
        <CardDescription>The assistant acts as you, and can never do more than your role allows.</CardDescription>
      </CardHeader>
      <CardContent>
        <form method="post" onSubmit={onSubmit} noValidate className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-[1fr_12rem]">
            <Field>
              <FieldLabel htmlFor="key-name">Name</FieldLabel>
              <Input id="key-name" value={name} maxLength={60} onChange={(e) => setName(e.target.value)} placeholder="Claude on my laptop" />
            </Field>
            <Field>
              <FieldLabel htmlFor="key-expiry">Stops working</FieldLabel>
              <NativeSelect id="key-expiry" value={expires} onChange={(e) => setExpires(e.target.value)}>
                {EXPIRY_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </NativeSelect>
            </Field>
          </div>

          <fieldset className="space-y-2">
            <legend className="mb-1 text-sm font-medium">What it may do</legend>
            <Permission checked disabled icon={FolderOpen} tone="sky" title="See tours, media and posts" text="Always on: it needs this to help." />
            <Permission
              checked={drafts}
              onChange={setDrafts}
              disabled={!info.canCreateDrafts}
              icon={PencilLine}
              tone="violet"
              title="Upload media and make drafts"
              text={info.canCreateDrafts ? 'Add tours, upload photos and videos, write and edit drafts.' : 'Reviewers can create view-only keys.'}
            />
            <Permission
              checked={schedule}
              onChange={setSchedule}
              disabled={!info.canSchedule}
              icon={CalendarClock}
              tone="amber"
              title="Schedule posts"
              text={info.canSchedule ? 'Put saved posts on the calendar for Facebook and Instagram.' : 'Only the agency owner can allow this.'}
            />
            <Permission
              checked={publish}
              onChange={setPublish}
              disabled={!info.canPublish}
              icon={Send}
              tone="coral"
              title="Publish right away"
              text={info.canPublish ? 'Post to Facebook and Instagram straight away. Paid ads are never allowed.' : 'Only the agency owner can allow this.'}
            />
          </fieldset>

          <Button type="submit" className="bg-violet-600 text-white hover:bg-violet-700" disabled={create.isPending || !name.trim()}>
            <KeyRound className="size-4" /> {create.isPending ? 'Creating…' : 'Create access key'}
          </Button>
        </form>
      </CardContent>
    </Card>
  );
}

function Permission({
  checked,
  onChange,
  disabled,
  icon,
  tone,
  title,
  text,
}: {
  checked: boolean;
  onChange?: (value: boolean) => void;
  disabled?: boolean;
  icon: LucideIcon;
  tone: Tone;
  title: string;
  text: string;
}) {
  return (
    <label className={cn('flex items-start gap-3 rounded-xl border p-3', disabled ? 'opacity-70' : 'cursor-pointer hover:bg-muted/50')}>
      <Checkbox checked={checked} disabled={disabled} onCheckedChange={(v) => onChange?.(v === true)} className="mt-1" />
      <IconTile icon={icon} tone={tone} size="sm" />
      <span className="space-y-0.5">
        <span className="block text-sm font-medium">{title}</span>
        <span className="block text-xs text-muted-foreground">{text}</span>
      </span>
    </label>
  );
}

// ── Setup ─────────────────────────────────────────────────────────────────────

type ToolId = 'claude-desktop' | 'claude-code' | 'cursor' | 'codex' | 'antigravity';

const TOOLS: { id: ToolId; label: string; where: string }[] = [
  { id: 'claude-desktop', label: 'Claude Desktop', where: 'Claude Desktop → Settings → Developer → Edit config, paste this, save and restart Claude.' },
  { id: 'claude-code', label: 'Claude Code', where: 'Run this once in a terminal.' },
  { id: 'cursor', label: 'Cursor', where: 'Cursor → Settings → Tools → New tool server, or add this to the file .cursor/mcp.json in your home folder.' },
  { id: 'codex', label: 'Codex', where: 'Add this to the file .codex/config.toml in your home folder, then restart Codex.' },
  {
    id: 'antigravity',
    label: 'Antigravity',
    where: 'Antigravity → agent panel → MCP Servers → Manage MCP Servers → View raw config. Paste this (or add the “travelpromo” part to what’s there), save, then refresh.',
  },
];

const PACKAGE = '@travelpromo/connector';
const KEY_PLACEHOLDER = '<your access key>';

/** Text for the assistant's own settings. Values are escaped the same way for both file kinds. */
function setupText(tool: ToolId, url: string, key: string, folders: string) {
  const env: Record<string, string> = { TRAVELPROMO_URL: url, TRAVELPROMO_KEY: key };
  if (folders.trim()) env.TRAVELPROMO_FOLDERS = folders.trim().split(/\r?\n/).map((f) => f.trim()).filter(Boolean).join(';');
  const q = (v: string) => JSON.stringify(v);
  switch (tool) {
    case 'claude-code':
      return `claude mcp add travelpromo --scope user ${Object.entries(env).map(([k, v]) => `-e ${k}=${q(v)}`).join(' ')} -- npx -y ${PACKAGE}`;
    case 'codex':
      return [
        '[mcp_servers.travelpromo]',
        'command = "npx"',
        `args = ["-y", ${q(PACKAGE)}]`,
        `env = { ${Object.entries(env).map(([k, v]) => `${k} = ${q(v)}`).join(', ')} }`,
      ].join('\n');
    default:
      return JSON.stringify({ mcpServers: { travelpromo: { command: 'npx', args: ['-y', PACKAGE], env } } }, null, 2);
  }
}

function SetupCard({ apiUrl, created }: { apiUrl: string; created: CreatedAccessKey | null }) {
  const [tool, setTool] = useState<ToolId>('claude-desktop');
  const [folders, setFolders] = useState('');
  const text = setupText(tool, apiUrl, created?.secret ?? KEY_PLACEHOLDER, folders);

  return (
    <Card className={cn(created && 'border-emerald-300 ring-2 ring-emerald-200 dark:border-emerald-400/40 dark:ring-emerald-400/20')}>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <Plug className="size-4 text-sky-500" /> Set up your assistant
        </CardTitle>
        <CardDescription>
          The assistant needs Node.js on the computer (free, nodejs.org). It only reads the folders you list here, nothing else.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        {created && (
          <div className="space-y-2 rounded-xl bg-emerald-50 p-3 text-sm dark:bg-emerald-400/10">
            <p className="flex items-center gap-2 font-medium text-emerald-800 dark:text-emerald-300">
              <ShieldCheck className="size-4" /> “{created.key.name}” is ready. Copy the key now: it won’t be shown again.
            </p>
            <CopyField value={created.secret} label="Access key" />
            <p className="text-xs text-muted-foreground">It’s already filled in below. Keep it private, like a password.</p>
          </div>
        )}

        <Field>
          <FieldLabel htmlFor="setup-folders">Folders on your computer it may read (one per line)</FieldLabel>
          <Textarea
            id="setup-folders"
            rows={2}
            value={folders}
            onChange={(e) => setFolders(e.target.value)}
            placeholder={'C:\\Users\\you\\Pictures\\Tours\n/Users/you/Pictures/Tours'}
            className="font-mono text-xs"
          />
          <FieldDescription>Leave empty to use only the media already in TravelPromo.</FieldDescription>
        </Field>

        <div className="flex flex-wrap gap-2" role="group" aria-label="Assistant">
          {TOOLS.map((t) => (
            <Button key={t.id} type="button" size="sm" variant={tool === t.id ? 'default' : 'outline'} aria-pressed={tool === t.id} onClick={() => setTool(t.id)}>
              {t.label}
            </Button>
          ))}
        </div>
        <p className="text-sm text-muted-foreground">{TOOLS.find((t) => t.id === tool)?.where}</p>
        <CopyBlock value={text} />
      </CardContent>
    </Card>
  );
}

function useCopy() {
  const [copied, setCopied] = useState(false);
  const copy = async (value: string) => {
    try {
      await navigator.clipboard.writeText(value);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      toast.error('Couldn’t copy. Select the text and copy it yourself.');
    }
  };
  return { copied, copy };
}

function CopyField({ value, label }: { value: string; label: string }) {
  const { copied, copy } = useCopy();
  return (
    <div className="flex gap-2">
      <Input readOnly value={value} className="bg-background font-mono text-xs" aria-label={label} onFocus={(e) => e.target.select()} />
      <Button type="button" variant="outline" onClick={() => copy(value)}>
        {copied ? <Check className="size-4 text-emerald-500" /> : <Copy className="size-4" />} {copied ? 'Copied' : 'Copy'}
      </Button>
    </div>
  );
}

function CopyBlock({ value }: { value: string }) {
  const { copied, copy } = useCopy();
  return (
    <div className="relative">
      <pre className="overflow-x-auto rounded-xl bg-slate-950 p-4 pr-24 text-xs leading-relaxed text-slate-100">{value}</pre>
      <Button type="button" size="sm" variant="secondary" className="absolute top-2 right-2" onClick={() => copy(value)}>
        {copied ? <Check className="size-4 text-emerald-500" /> : <Copy className="size-4" />} {copied ? 'Copied' : 'Copy'}
      </Button>
    </div>
  );
}

// ── Keys ──────────────────────────────────────────────────────────────────────

function KeyList({ keys }: { keys: AccessKey[] }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <ShieldCheck className="size-4 text-emerald-500" /> Access keys
        </CardTitle>
        <CardDescription>Revoke a key and that assistant stops working at once. Removing a teammate also stops their keys.</CardDescription>
      </CardHeader>
      <CardContent className={cn(keys.length > 0 && 'divide-y p-0')}>
        {keys.length === 0 ? (
          <EmptyState icon={KeyRound} tone="violet" title="No access keys yet" description="Create one above to connect your first assistant." />
        ) : (
          keys.map((k) => <KeyRow key={k.id} accessKey={k} />)
        )}
      </CardContent>
    </Card>
  );
}

function KeyRow({ accessKey: k }: { accessKey: AccessKey }) {
  const revoke = useRevokeAccessKey();
  const onRevoke = () => {
    if (!window.confirm(`Revoke “${k.name}”? The assistant using it stops working right away.`)) return;
    revoke.mutate(k.id, { onSuccess: () => toast.success(`“${k.name}” was revoked.`), onError: (e) => toast.error(errorMessage(e)) });
  };
  const expired = !k.active && !k.revokedAt;

  return (
    <div className={cn('flex flex-wrap items-center gap-3 px-6 py-3', !k.active && 'opacity-60')}>
      <IconTile icon={KeyRound} tone={k.active ? 'violet' : 'gray'} size="sm" />
      <div className="min-w-0 flex-1 space-y-1">
        <p className="flex flex-wrap items-center gap-2 text-sm font-medium">
          {k.name}
          <code className="rounded bg-muted px-1.5 text-xs text-muted-foreground">{k.prefix}…</code>
          {!k.isYours && <span className="text-xs font-normal text-muted-foreground">{k.ownerName}</span>}
        </p>
        <div className="flex flex-wrap gap-1">
          {k.revokedAt ? (
            <ToneBadge tone="red">Revoked</ToneBadge>
          ) : expired ? (
            <ToneBadge tone="gray">Expired</ToneBadge>
          ) : (
            <>
              <ToneBadge tone="sky" icon={FolderOpen}>
                View
              </ToneBadge>
              {k.canCreateDrafts && (
                <ToneBadge tone="violet" icon={PencilLine}>
                  Drafts
                </ToneBadge>
              )}
              {k.canSchedule && (
                <ToneBadge tone="amber" icon={CalendarClock}>
                  Schedule
                </ToneBadge>
              )}
              {k.canPublish && (
                <ToneBadge tone="coral" icon={Send}>
                  Publish
                </ToneBadge>
              )}
            </>
          )}
        </div>
        <p className="text-xs text-muted-foreground">
          Last used {k.lastUsedAt ? dateTime.format(new Date(k.lastUsedAt)) : 'never'} · created {date.format(new Date(k.createdAt))}
          {k.expiresAt && k.active && ` · stops working ${date.format(new Date(k.expiresAt))}`}
        </p>
      </div>
      {k.active && (
        <Button type="button" variant="outline" size="sm" className="text-red-600 hover:text-red-700" onClick={onRevoke} disabled={revoke.isPending}>
          <Trash2 className="size-4" /> Revoke
        </Button>
      )}
    </div>
  );
}

// ── Activity ──────────────────────────────────────────────────────────────────

/** What an assistant did, in plain words (the log records which part of TravelPromo it changed). */
const ACTIONS: [RegExp, string][] = [
  [/^POST \/tours$/, 'Added a tour'],
  [/^PUT \/tours\//, 'Updated a tour'],
  [/^POST \/media$/, 'Uploaded a photo or video'],
  [/^PUT \/media\//, 'Updated a photo or video'],
  [/^POST \/music$/, 'Added a music track'],
  [/^POST \/folders\/move$/, 'Moved items into a folder'],
  [/^POST \/folders$/, 'Created a folder'],
  [/^POST \/campaigns\/from-copy$/, 'Sent ready-made posts'],
  [/^POST \/campaigns$/, 'Started new drafts'],
  [/^POST \/campaigns\/.+\/revisions$/, 'Asked for changes to drafts'],
  [/^POST \/campaigns\/.+\/retry$/, 'Tried drafts again'],
  [/^PUT \/posts\//, 'Edited a post’s text'],
  [/^POST \/posts\/save$/, 'Saved posts to the library'],
  [/^POST \/posts\/.+\/publications$/, 'Scheduled or published a post'],
  [/^PATCH \/publications\//, 'Changed a scheduled post'],
  [/^POST \/publications\/.+\/cancel$/, 'Cancelled a scheduled post'],
];

function describe(action: string) {
  const normalized = action.replace(/^(\w+) \/api\//, '$1 /').replace(/\{[^}]+\}/g, 'x');
  return ACTIONS.find(([pattern]) => pattern.test(normalized))?.[1] ?? 'Changed something';
}

function ActivityCard() {
  const activity = useAccessKeyActivity();
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <History className="size-4 text-amber-500" /> Recent activity
        </CardTitle>
        <CardDescription>The latest changes made by connected assistants.</CardDescription>
      </CardHeader>
      <CardContent className={cn(activity.data?.length && 'divide-y p-0')}>
        {activity.isPending ? (
          <Skeleton className="h-16 w-full" />
        ) : activity.isError ? (
          <p className="text-sm text-destructive">{errorMessage(activity.error)}</p>
        ) : activity.data.length === 0 ? (
          <EmptyState icon={History} tone="amber" title="Nothing yet" description="Uploads, drafts and other changes will show up here." />
        ) : (
          activity.data.map((a) => (
            <div key={a.id} className="flex flex-wrap items-center gap-3 px-6 py-2.5 text-sm">
              <span className="min-w-0 flex-1">
                <span className="font-medium">{describe(a.action)}</span> <span className="text-muted-foreground">· {a.keyName}</span>
              </span>
              {a.statusCode >= 400 && <ToneBadge tone="red">Refused</ToneBadge>}
              <span className="text-xs text-muted-foreground">{dateTime.format(new Date(a.at))}</span>
            </div>
          ))
        )}
      </CardContent>
    </Card>
  );
}
