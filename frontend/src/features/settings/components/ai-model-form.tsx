'use client';

import { BrainCircuit, CheckCircle2, ExternalLink, Eye, KeyRound, ListRestart, Lock, PlugZap, Save, Sparkles, Trash2, XCircle } from 'lucide-react';
import { useState } from 'react';
import { toast } from 'sonner';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Checkbox } from '@/components/ui/checkbox';
import { Field, FieldDescription, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { usePermissions } from '@/features/team/api';
import {
  useAiModelSettings,
  useListAiModels,
  useRemoveAiModel,
  useSaveAiModel,
  useTestAiModel,
  type AiModelSettings,
  type AiProvider,
  type AiProviderInfo,
} from '../ai-model-api';

const dateTime = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

/** Settings → AI model: the built-in AI (included) or the agency's own provider and key. */
export function AiModelForm() {
  const settings = useAiModelSettings();
  const { canManageTeam: isOwner } = usePermissions();

  if (settings.isPending) return <Skeleton className="h-96 w-full" />;
  if (settings.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(settings.error)}</AlertDescription>
      </Alert>
    );
  }
  // Keyed so the form restarts from the saved values after save/remove.
  const s = settings.data;
  return <Editor key={`${s.provider}-${s.model}-${s.keyHint}-${s.usingOwnModel}`} saved={s} isOwner={isOwner} />;
}

function Editor({ saved, isOwner }: { saved: AiModelSettings; isOwner: boolean }) {
  const [own, setOwn] = useState(saved.usingOwnModel);
  const [provider, setProvider] = useState<AiProvider>(saved.provider ?? 'OpenAI');
  const [model, setModel] = useState(saved.model ?? '');
  const [baseUrl, setBaseUrl] = useState(saved.baseUrl ?? '');
  const [apiKey, setApiKey] = useState('');
  const [jobs, setJobs] = useState({ useForCopy: saved.usingOwnModel ? saved.useForCopy : true, useForDrafts: saved.usingOwnModel ? saved.useForDrafts : true, useForTagging: saved.useForTagging, useForChat: saved.useForChat });
  const [loaded, setLoaded] = useState<string[] | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});

  const save = useSaveAiModel();
  const remove = useRemoveAiModel();
  const test = useTestAiModel();
  const list = useListAiModels();

  const info = saved.providers.find((p) => p.id === provider)!;
  const normalizeUrl = (url: string | null) => (url ?? '').trim().replace(/\/+$/, '');
  // The saved key is usable only for the same provider (and, for a custom service, the same address).
  const keySaved = saved.usingOwnModel && saved.provider === provider && (!info.needsBaseUrl || normalizeUrl(baseUrl) === normalizeUrl(saved.baseUrl));
  const models = loaded ?? info.suggestedModels;
  const probe = { provider, model: model || null, baseUrl: info.needsBaseUrl ? baseUrl || null : null, apiKey: apiKey || null };
  const disabled = !isOwner;

  const pickProvider = (p: AiProviderInfo) => {
    if (p.id === provider) return;
    setProvider(p.id);
    setModel(saved.provider === p.id ? (saved.model ?? '') : (p.suggestedModels[0] ?? ''));
    // A key is for one provider only: never carry a typed key over to another one.
    setApiKey('');
    setLoaded(null);
    setFieldErrors({});
    test.reset();
    list.reset();
    if (!p.understandsImages) setJobs((j) => ({ ...j, useForTagging: false }));
  };

  const fieldError = (error: unknown) => {
    const found: Record<string, string> = {};
    applyFieldErrors(error, (name, e) => (found[name] = e.message), ['provider', 'model', 'baseUrl', 'apiKey', 'useForCopy'] as const);
    setFieldErrors(found);
    if (!Object.keys(found).length) toast.error(errorMessage(error));
  };

  const onSave = () => {
    setFieldErrors({});
    save.mutate(
      { provider, model: model.trim(), baseUrl: info.needsBaseUrl ? baseUrl.trim() : null, apiKey: apiKey.trim() || null, ...jobs },
      { onSuccess: () => toast.success('Saved. These jobs now use your own AI model.'), onError: fieldError },
    );
  };

  const onBuiltIn = () => {
    if (!saved.usingOwnModel) return setOwn(false);
    if (!window.confirm('Switch back to the built-in AI? Your saved API key will be deleted.')) return;
    remove.mutate(undefined, { onSuccess: () => toast.success('Switched back to the built-in AI.'), onError: (e) => toast.error(errorMessage(e)) });
  };

  const onTest = () => {
    setFieldErrors({});
    test.mutate(probe, { onError: fieldError });
  };

  const onLoadModels = () =>
    list.mutate(probe, {
      onSuccess: (ids) => {
        setLoaded(ids);
        toast.success(ids.length ? `${ids.length} models available on your account.` : 'Your account didn’t list any models; type the name instead.');
      },
      onError: fieldError,
    });

  const result = test.data ?? (saved.lastTestedAt && keySaved ? { ok: !!saved.lastTestOk, message: saved.lastTestMessage ?? '' } : null);

  return (
    <div className="space-y-6">
      {!isOwner && (
        <Alert>
          <Lock className="size-4" />
          <AlertDescription>Only the agency owner can change the AI model. You can see what’s in use.</AlertDescription>
        </Alert>
      )}

      <div className="grid gap-3 sm:grid-cols-2" role="radiogroup" aria-label="AI model">
        <ModeCard
          selected={!own}
          disabled={disabled || remove.isPending}
          onClick={onBuiltIn}
          icon={Sparkles}
          title="Built-in AI"
          badge="Included"
          text="Works out of the box. Nothing to set up and no extra account needed."
        />
        <ModeCard
          selected={own}
          disabled={disabled}
          onClick={() => setOwn(true)}
          icon={BrainCircuit}
          title="My own AI provider"
          badge="Your account"
          text="Use your own account with a provider you already pay for. Its usage is billed to you by that provider."
        />
      </div>

      {own && (
        <>
          <Card>
            <CardHeader>
              <CardTitle>Provider</CardTitle>
              <CardDescription>Pick the company you have an account with.</CardDescription>
            </CardHeader>
            <CardContent>
              <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
                {saved.providers.map((p) => (
                  <button
                    key={p.id}
                    type="button"
                    disabled={disabled}
                    aria-pressed={p.id === provider}
                    onClick={() => pickProvider(p)}
                    className={cn(
                      'flex flex-col items-start gap-1 rounded-xl border p-3 text-left text-sm transition-colors disabled:opacity-60',
                      p.id === provider ? 'border-transparent bg-violet-100 ring-2 ring-violet-500/60 dark:bg-violet-400/15' : 'hover:bg-muted',
                    )}
                  >
                    <span className="font-medium">{p.name}</span>
                    {!p.understandsImages && <span className="text-xs text-muted-foreground">Text only (no photo tagging)</span>}
                  </button>
                ))}
              </div>
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Connection</CardTitle>
              <CardDescription>
                Your key is encrypted, never shown again, and only used for your agency’s jobs.
                {info.keyHelpUrl && (
                  <>
                    {' '}
                    <a href={info.keyHelpUrl} target="_blank" rel="noreferrer" className="inline-flex items-center gap-0.5 font-medium text-primary underline-offset-4 hover:underline">
                      Get a key <ExternalLink className="size-3" />
                    </a>
                  </>
                )}
              </CardDescription>
            </CardHeader>
            <CardContent>
              <FieldGroup>
                {info.needsBaseUrl && (
                  <Field data-invalid={!!fieldErrors.baseUrl}>
                    <FieldLabel htmlFor="ai-base-url">Service address</FieldLabel>
                    <Input id="ai-base-url" type="url" placeholder="https://ai.example.com/v1" value={baseUrl} disabled={disabled} onChange={(e) => setBaseUrl(e.target.value)} />
                    <FieldDescription>The address your service gives for its OpenAI-compatible API, usually ending in /v1.</FieldDescription>
                    {fieldErrors.baseUrl && <p className="text-sm text-destructive">{fieldErrors.baseUrl}</p>}
                  </Field>
                )}
                <Field data-invalid={!!fieldErrors.apiKey}>
                  <FieldLabel htmlFor="ai-key">API key</FieldLabel>
                  <Input
                    id="ai-key"
                    type="password"
                    autoComplete="off"
                    placeholder={keySaved ? `Saved key ${saved.keyHint ?? ''} · paste a new one to replace it` : 'Paste your key'}
                    value={apiKey}
                    disabled={disabled}
                    onChange={(e) => setApiKey(e.target.value)}
                  />
                  {fieldErrors.apiKey && <p className="text-sm text-destructive">{fieldErrors.apiKey}</p>}
                </Field>
                <Field data-invalid={!!fieldErrors.model}>
                  <FieldLabel htmlFor="ai-model">Model</FieldLabel>
                  <div className="flex flex-wrap gap-2">
                    <Input
                      id="ai-model"
                      list="ai-model-options"
                      className="min-w-0 flex-1"
                      placeholder="Type or pick a model"
                      value={model}
                      disabled={disabled}
                      onChange={(e) => setModel(e.target.value)}
                    />
                    <datalist id="ai-model-options">
                      {models.map((m) => (
                        <option key={m} value={m} />
                      ))}
                    </datalist>
                    <Button type="button" variant="soft" size="sm" className="h-8" disabled={disabled || list.isPending} onClick={onLoadModels}>
                      <ListRestart className="size-3.5" /> {list.isPending ? 'Loading…' : 'Load my models'}
                    </Button>
                  </div>
                  <FieldDescription>
                    {loaded ? `Showing the ${loaded.length} models on your account.` : 'Suggestions shown; load the full list from your account, or type any model name.'}
                  </FieldDescription>
                  {fieldErrors.model && <p className="text-sm text-destructive">{fieldErrors.model}</p>}
                </Field>
              </FieldGroup>
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>What it’s used for</CardTitle>
              <CardDescription>Anything you leave unticked keeps using the built-in AI.</CardDescription>
            </CardHeader>
            <CardContent className="space-y-3">
              <JobToggle id="job-copy" checked={jobs.useForCopy} disabled={disabled} onChange={(v) => setJobs((j) => ({ ...j, useForCopy: v }))}
                title="Captions and post text" text="Hooks, captions, hashtags and on-screen text for every format." />
              <JobToggle id="job-draft" checked={jobs.useForDrafts} disabled={disabled} onChange={(v) => setJobs((j) => ({ ...j, useForDrafts: v }))}
                title="Tour drafts" text="Turning your notes into a filled tour form." />
              <JobToggle id="job-tagging" checked={jobs.useForTagging} disabled={disabled || !info.understandsImages} onChange={(v) => setJobs((j) => ({ ...j, useForTagging: v }))}
                title="Photo and video tagging" text={info.understandsImages ? 'Describing your uploads so the best shots are picked. Needs a model that can see images.' : 'This provider’s models can’t look at photos.'} />
              <JobToggle id="job-chat" checked={jobs.useForChat} disabled={disabled} onChange={(v) => setJobs((j) => ({ ...j, useForChat: v }))}
                title="WhatsApp chats" text="The assistant that answers customers in your WhatsApp inbox (voice notes are always written out by the built-in AI)." />
              {fieldErrors.useForCopy && <p className="text-sm text-destructive">{fieldErrors.useForCopy}</p>}
              <p className="flex items-start gap-1.5 rounded-lg bg-muted/60 p-2.5 text-xs text-muted-foreground">
                <Eye className="mt-0.5 size-3.5 shrink-0" aria-hidden="true" />
                Matching your library to each scene and AI video clips always use the built-in AI, so your existing library keeps working.
              </p>
            </CardContent>
          </Card>

          {result && (
            <Alert className={result.ok ? 'border-emerald-300 bg-emerald-50 text-emerald-950 dark:border-emerald-400/30 dark:bg-emerald-400/10 dark:text-emerald-100' : undefined} variant={result.ok ? 'default' : 'destructive'}>
              {result.ok ? <CheckCircle2 className="size-4" /> : <XCircle className="size-4" />}
              <AlertDescription className="text-inherit">
                {result.message}
                {!test.data && saved.lastTestedAt && <span className="opacity-70"> · checked {dateTime.format(new Date(saved.lastTestedAt))}</span>}
              </AlertDescription>
            </Alert>
          )}

          {isOwner && (
            <div className="flex flex-wrap items-center gap-2">
              <Button onClick={onSave} disabled={save.isPending || !model.trim() || (!apiKey.trim() && !keySaved)}>
                <Save className="size-4" /> {save.isPending ? 'Saving…' : 'Save'}
              </Button>
              <Button variant="soft" onClick={onTest} disabled={test.isPending || !model.trim() || (!apiKey.trim() && !keySaved)}>
                <PlugZap className="size-4" /> {test.isPending ? 'Testing…' : 'Test connection'}
              </Button>
              {keySaved && (
                <ToneBadge tone="slate" icon={KeyRound}>
                  Key saved {saved.keyHint}
                </ToneBadge>
              )}
              {saved.usingOwnModel && (
                <Button variant="ghost" className="ml-auto text-muted-foreground hover:text-destructive" onClick={onBuiltIn} disabled={remove.isPending}>
                  <Trash2 className="size-4" /> Remove and use the built-in AI
                </Button>
              )}
            </div>
          )}
        </>
      )}
    </div>
  );
}

function ModeCard({ selected, disabled, onClick, icon: Icon, title, badge, text }: {
  selected: boolean; disabled: boolean; onClick: () => void; icon: typeof Sparkles; title: string; badge: string; text: string;
}) {
  return (
    <button
      type="button"
      role="radio"
      aria-checked={selected}
      disabled={disabled}
      onClick={onClick}
      className={cn(
        'flex flex-col gap-2 rounded-2xl border bg-card p-4 text-left transition-colors disabled:cursor-default',
        selected ? 'border-transparent ring-2 ring-teal-500/60' : !disabled && 'hover:bg-muted',
      )}
    >
      <span className="flex items-center gap-2">
        <span className={cn('flex size-8 items-center justify-center rounded-lg', selected ? 'bg-teal-600 text-white' : 'bg-teal-100 text-teal-800 dark:bg-teal-400/15 dark:text-teal-300')}>
          <Icon className="size-4" aria-hidden="true" />
        </span>
        <span className="font-semibold">{title}</span>
        <ToneBadge tone={selected ? 'teal' : 'gray'} className="ml-auto">
          {badge}
        </ToneBadge>
      </span>
      <span className="text-sm text-muted-foreground">{text}</span>
    </button>
  );
}

function JobToggle({ id, checked, disabled, onChange, title, text }: { id: string; checked: boolean; disabled: boolean; onChange: (v: boolean) => void; title: string; text: string }) {
  return (
    <Field orientation="horizontal" className={cn(disabled && 'opacity-70')}>
      <Checkbox id={id} checked={checked} disabled={disabled} onCheckedChange={(v) => onChange(v === true)} aria-labelledby={`${id}-label`} />
      <div>
        <FieldLabel id={`${id}-label`} htmlFor={id} className="font-medium">{title}</FieldLabel>
        <FieldDescription>{text}</FieldDescription>
      </div>
    </Field>
  );
}
