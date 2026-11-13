'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { Camera, CheckCircle2, ChevronDown, Clock, Flag, KeyRound, Lock, LogIn, Megaphone, Plug, RefreshCw, Unplug } from 'lucide-react';
import { useRouter, useSearchParams } from 'next/navigation';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { toast } from 'sonner';
import { z } from 'zod';
import { EmptyState } from '@/components/empty-state';
import { NativeSelect } from '@/components/native-select';
import { PageHeader } from '@/components/page-header';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Checkbox } from '@/components/ui/checkbox';
import { Dialog, DialogBody, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import { usePermissions } from '@/features/team/api';
import {
  isExpired,
  useConnectMetaAccount,
  useDisconnectMetaAccount,
  useFinishMetaConnect,
  useMetaAccounts,
  useMetaConnectSession,
  useMetaLoginStatus,
  useStartMetaLogin,
  type MetaAccount,
} from '../api';

const digits = (label: string) => z.string().trim().regex(/^\d*$/, `${label} has digits only.`);

const schema = z.object({
  facebookPageId: digits('The Page number').min(1, 'Enter the Page number.'),
  pageName: z.string().trim().min(1, 'Enter the Page name.').max(200),
  instagramBusinessAccountId: digits('The Instagram account number'),
  // People paste it with or without Facebook's "act_" prefix; the API needs the prefix.
  adAccountId: z.string().trim().regex(/^(act_)?\d*$/, 'The ad account number has digits only.'),
  accessToken: z.string().trim().min(20, 'Paste the full connection key.'),
  tokenExpiresAt: z.string(),
});

const withActPrefix = (value: string) => (value ? (value.startsWith('act_') ? value : `act_${value}`) : null);
type Values = z.infer<typeof schema>;
const FIELDS = ['facebookPageId', 'pageName', 'instagramBusinessAccountId', 'adAccountId', 'accessToken', 'tokenExpiresAt'] as const;

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' });

const FACEBOOK_BLUE = 'bg-[#1877F2] text-white hover:bg-[#166FE5]';

export function MetaAccounts() {
  const accounts = useMetaAccounts();
  const { canEdit } = usePermissions();
  const params = useSearchParams();
  const router = useRouter();
  const sessionId = params.get('connect');
  const metaError = params.get('metaError');

  return (
    <>
      <PageHeader
        title="Meta accounts"
        description="Facebook Pages (with their Instagram and ad accounts) that your posts publish to."
        icon={Plug}
        tone="orange"
      />
      {metaError && (
        <Alert variant="destructive" className="mb-6">
          <AlertDescription>{metaError}</AlertDescription>
        </Alert>
      )}
      <div className="grid items-start gap-8 lg:grid-cols-[minmax(0,1fr)_420px]">
        <div className="space-y-3">
          {accounts.isPending && <Skeleton className="h-24 w-full" />}
          {accounts.isError && (
            <Alert variant="destructive">
              <AlertDescription>{errorMessage(accounts.error)}</AlertDescription>
            </Alert>
          )}
          {accounts.data?.length === 0 && (
            <EmptyState icon={Plug} tone="orange" title="Connect your first Page" description="Sign in with Facebook to pick the Pages your posts go to." />
          )}
          {accounts.data?.map((account) => <AccountCard key={account.id} account={account} canEdit={canEdit} />)}
        </div>
        <div className="space-y-4">
          <FacebookLoginCard canEdit={canEdit} />
          {canEdit && (
            <details className="group rounded-2xl border bg-card">
              <summary className="flex cursor-pointer list-none items-center gap-2 px-4 py-3 text-sm font-medium">
                <KeyRound className="size-4 text-muted-foreground" /> Connect manually (for support)
                <ChevronDown className="ml-auto size-4 text-muted-foreground transition-transform group-open:rotate-180" />
              </summary>
              <div className="border-t p-1">
                <ConnectForm />
              </div>
            </details>
          )}
        </div>
      </div>
      {sessionId && <PagePickerDialog sessionId={sessionId} onClose={() => router.replace('/integrations')} />}
    </>
  );
}

function FacebookLoginCard({ canEdit }: { canEdit: boolean }) {
  const status = useMetaLoginStatus();
  const start = useStartMetaLogin();

  return (
    <Card className="overflow-hidden">
      <div className="h-1.5 bg-linear-to-r from-[#1877F2] via-pink-500 to-amber-400" />
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <Flag className="size-4 text-[#1877F2]" /> Connect with Facebook
        </CardTitle>
        <CardDescription>
          Sign in once and pick your Pages; their Instagram accounts and ad accounts come along. Ads are always created paused.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        {status.data?.available === false ? (
          <Alert>
            <AlertDescription className="space-y-2 text-sm">
              <p>Connecting with Facebook isn’t available yet. Please contact support to switch it on for your agency.</p>
            </AlertDescription>
          </Alert>
        ) : (
          <Button
            size="lg"
            className={cn('w-full', FACEBOOK_BLUE)}
            disabled={!canEdit || status.isPending || start.isPending}
            onClick={() => start.mutate(undefined, { onError: (e) => toast.error(errorMessage(e)) })}
          >
            <LogIn className="size-4" /> {start.isPending ? 'Opening Facebook…' : 'Continue with Facebook'}
          </Button>
        )}
        {!canEdit && <p className="text-xs text-muted-foreground">Only owners and editors can connect Pages.</p>}
      </CardContent>
    </Card>
  );
}

function PagePickerDialog({ sessionId, onClose }: { sessionId: string; onClose: () => void }) {
  const session = useMetaConnectSession(sessionId);
  const finish = useFinishMetaConnect(sessionId);
  const [picked, setPicked] = useState<string[] | null>(null);
  const [adAccount, setAdAccount] = useState<string>('');
  const s = session.data;
  // Default: everything Facebook returned that isn't connected yet.
  const selection = picked ?? s?.pages.filter((p) => !s.alreadyConnectedPageIds.includes(p.id)).map((p) => p.id) ?? [];
  const toggle = (id: string) => setPicked(selection.includes(id) ? selection.filter((x) => x !== id) : [...selection, id]);

  const onConnect = () =>
    finish.mutate(
      { pageIds: selection, adAccountId: adAccount || null },
      {
        onSuccess: (accounts) => {
          toast.success(`${accounts.length} Page${accounts.length === 1 ? '' : 's'} connected.`);
          onClose();
        },
        onError: (e) => toast.error(errorMessage(e)),
      },
    );

  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>Choose Pages to connect</DialogTitle>
          <DialogDescription>{s ? `Signed in to Facebook as ${s.facebookUserName}.` : 'Loading what your Facebook account can manage…'}</DialogDescription>
        </DialogHeader>
        <DialogBody>
        {session.isPending && <Skeleton className="h-40 w-full" />}
        {session.isError && (
          <Alert variant="destructive">
            <AlertDescription>This Facebook sign-in has expired or was already used. Connect again.</AlertDescription>
          </Alert>
        )}
        {s && s.pages.length === 0 && (
          <Alert>
            <AlertDescription>
              Facebook didn’t return any Pages. Make sure you manage at least one Page and granted access to it during sign-in.
            </AlertDescription>
          </Alert>
        )}
        {s && s.pages.length > 0 && (
          <div className="space-y-4">
            <div className="space-y-2" role="group" aria-label="Pages">
              {s.pages.map((page) => {
                const checked = selection.includes(page.id);
                return (
                  <label
                    key={page.id}
                    className={cn('flex cursor-pointer items-center gap-3 rounded-xl border p-3', checked && 'border-transparent bg-[#1877F2]/5 ring-2 ring-[#1877F2]/60')}
                  >
                    <Checkbox checked={checked} onCheckedChange={() => toggle(page.id)} aria-label={page.name} />
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-sm font-medium">{page.name}</span>
                      <span className="flex flex-wrap gap-1 pt-1">
                        {page.instagramBusinessAccountId ? (
                          <ToneBadge tone="pink" icon={Camera}>
                            {page.instagramUsername ? `@${page.instagramUsername}` : 'Instagram'}
                          </ToneBadge>
                        ) : (
                          <ToneBadge tone="gray">No Instagram</ToneBadge>
                        )}
                        {s.alreadyConnectedPageIds.includes(page.id) && <ToneBadge tone="teal" icon={RefreshCw}>Reconnect</ToneBadge>}
                      </span>
                    </span>
                  </label>
                );
              })}
            </div>
            <Field>
              <FieldLabel htmlFor="ad-account">Ad account for paid ads (optional)</FieldLabel>
              <NativeSelect id="ad-account" value={adAccount} onChange={(e) => setAdAccount(e.target.value)}>
                <option value="">No paid ads</option>
                {s.adAccounts.map((a) => (
                  <option key={a.id} value={a.id}>
                    {a.name}
                    {a.currency ? ` (${a.currency})` : ''}
                  </option>
                ))}
              </NativeSelect>
              <FieldDescription>
                {s.adAccounts.length ? 'Used for every Page you connect now. Ads are always created paused.' : 'No ad accounts were shared during sign-in.'}
              </FieldDescription>
            </Field>
          </div>
        )}
        </DialogBody>
        <DialogFooter>
          <Button variant="ghost" onClick={onClose}>
            Cancel
          </Button>
          <Button className={FACEBOOK_BLUE} disabled={!s || selection.length === 0 || finish.isPending} onClick={onConnect}>
            <Lock className="size-4" /> {finish.isPending ? 'Connecting…' : `Connect ${selection.length || ''} Page${selection.length === 1 ? '' : 's'}`}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

function AccountCard({ account, canEdit }: { account: MetaAccount; canEdit: boolean }) {
  const expired = isExpired(account);
  const disconnect = useDisconnectMetaAccount();
  const onDisconnect = () => {
    if (!window.confirm(`Disconnect ${account.pageName}? Scheduled posts to this Page won’t go out until you connect it again.`)) return;
    disconnect.mutate(account.id, { onSuccess: () => toast.success(`${account.pageName} disconnected.`), onError: (e) => toast.error(errorMessage(e)) });
  };

  return (
    <Card className={cn(account.revokedAt && 'opacity-80')}>
      <CardHeader>
        <div className="flex items-start justify-between gap-3">
          <div>
            <CardTitle className="flex items-center gap-2">
              <Flag className="size-4 text-[#1877F2]" /> {account.pageName}
            </CardTitle>
            <CardDescription>Facebook Page</CardDescription>
          </div>
          {account.revokedAt ? (
            <ToneBadge tone="gray" icon={Unplug}>
              Disconnected
            </ToneBadge>
          ) : expired ? (
            <ToneBadge tone="red" icon={Clock}>
              Connection expired
            </ToneBadge>
          ) : (
            <ToneBadge tone="emerald" icon={CheckCircle2}>
              Connected
            </ToneBadge>
          )}
        </div>
      </CardHeader>
      <CardContent className="space-y-3 text-sm text-muted-foreground">
        <div className="flex flex-wrap gap-x-6 gap-y-2">
          <span className="flex items-center gap-1.5">
            <Camera className="size-4 text-pink-500" /> {account.instagramBusinessAccountId ? 'Instagram connected' : 'No Instagram account'}
          </span>
          <span className="flex items-center gap-1.5">
            <Megaphone className="size-4 text-amber-500" /> {account.adAccountId ? 'Ad account connected' : 'No ad account'}
          </span>
          <span>
            {account.viaFacebookLogin ? 'Connected with Facebook' : 'Connected manually'}
            {account.tokenExpiresAt && ` · reconnect by ${dateFormat.format(new Date(account.tokenExpiresAt))}`}
          </span>
        </div>
        {account.revokedReason && <p className="text-xs">{account.revokedReason} Use “Continue with Facebook” to reconnect.</p>}
        {canEdit && !account.revokedAt && (
          <Button variant="ghost" size="sm" className="text-muted-foreground hover:text-destructive" disabled={disconnect.isPending} onClick={onDisconnect}>
            <Unplug className="size-3.5" /> Disconnect
          </Button>
        )}
      </CardContent>
    </Card>
  );
}

function ConnectForm() {
  const connect = useConnectMetaAccount();
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { facebookPageId: '', pageName: '', instagramBusinessAccountId: '', adAccountId: '', accessToken: '', tokenExpiresAt: '' },
  });
  const { errors } = form.formState;

  const onSubmit = form.handleSubmit((values) =>
    connect.mutate(
      {
        facebookPageId: values.facebookPageId,
        pageName: values.pageName,
        instagramBusinessAccountId: values.instagramBusinessAccountId || null,
        adAccountId: withActPrefix(values.adAccountId),
        accessToken: values.accessToken,
        tokenExpiresAt: values.tokenExpiresAt ? new Date(`${values.tokenExpiresAt}T00:00:00Z`).toISOString() : null,
      },
      {
        onSuccess: (account) => {
          form.reset();
          toast.success(`${account.pageName} connected.`);
        },
        onError: (error) => {
          if (!applyFieldErrors(error, form.setError, FIELDS)) toast.error(errorMessage(error));
        },
      },
    ),
  );

  const text = (name: (typeof FIELDS)[number], label: string, placeholder: string, extra?: { type?: string; hint?: string }) => (
    <Field data-invalid={!!errors[name]}>
      <FieldLabel htmlFor={name}>{label}</FieldLabel>
      <Input
        id={name}
        type={extra?.type ?? 'text'}
        placeholder={placeholder}
        autoComplete="off"
        aria-invalid={!!errors[name]}
        {...form.register(name)}
      />
      {extra?.hint && <FieldDescription>{extra.hint}</FieldDescription>}
      <FieldError errors={[errors[name]]} />
    </Field>
  );

  return (
    <Card className="border-0 shadow-none">
      <CardHeader>
        <CardTitle>Connect a Page manually</CardTitle>
        <CardDescription>
          Only needed when support sets up your Page for you. Enter the details they give you; the connection key is
          encrypted and never shown again.
        </CardDescription>
      </CardHeader>
      <CardContent>
        {/* method="post": a submit before hydration must never put the access token in the URL. */}
        <form method="post" onSubmit={onSubmit} noValidate>
          <FieldGroup>
            {text('pageName', 'Page name', 'Sunrise Tours')}
            {text('facebookPageId', 'Page number', '', { hint: 'Digits only.' })}
            {text('instagramBusinessAccountId', 'Instagram account number (optional)', '', { hint: 'Needed to post to Instagram.' })}
            {text('adAccountId', 'Ad account number (optional)', '', { hint: 'Needed to create paid ads.' })}
            {text('accessToken', 'Connection key', '', { type: 'password' })}
            {text('tokenExpiresAt', 'Key valid until (optional)', '', { type: 'date' })}
            <Button type="submit" disabled={connect.isPending}>
              <Lock className="size-4" />
              {connect.isPending ? 'Connecting…' : 'Connect securely'}
            </Button>
          </FieldGroup>
        </form>
      </CardContent>
    </Card>
  );
}
