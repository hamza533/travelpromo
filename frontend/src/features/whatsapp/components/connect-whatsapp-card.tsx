'use client';

import { CheckCircle2, History, Inbox, Loader2, MessagesSquare, PlugZap, Smartphone, TriangleAlert, Unplug } from 'lucide-react';
import Link from 'next/link';
import { toast } from 'sonner';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { IconTile } from '@/components/ui/icon-tile';
import { Skeleton } from '@/components/ui/skeleton';
import { errorMessage } from '@/lib/api-client';
import { launchWhatsAppSignup } from '@/lib/facebook-sdk';
import { useCompleteSignup, useConnectTestNumber, useDisconnectWhatsApp, useSyncPhoneApp, useWhatsAppConnection } from '@/features/inbox/api';

const date = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' });

const MODE_LABEL = {
  EmbeddedSignup: 'WhatsApp Business',
  Coexistence: 'Shared with the WhatsApp Business app',
  DevConfig: 'Test number',
} as const;

/** Connect the agency's WhatsApp Business number so customer chats arrive in the Inbox. */
export function ConnectWhatsAppCard({ isOwner }: { isOwner: boolean }) {
  const connection = useWhatsAppConnection();
  const signup = useCompleteSignup();
  const testNumber = useConnectTestNumber();
  const sync = useSyncPhoneApp();
  const disconnect = useDisconnectWhatsApp();
  const busy = signup.isPending || testNumber.isPending || sync.isPending || disconnect.isPending;

  if (connection.isPending) return <Skeleton className="h-40 w-full" />;
  if (connection.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(connection.error)}</AlertDescription>
      </Alert>
    );
  }
  const c = connection.data;

  const onConnect = async () => {
    if (!c.appId || !c.signupConfigId) return;
    try {
      const result = await launchWhatsAppSignup(c.appId, c.signupConfigId);
      signup.mutate(result, {
        onSuccess: () => toast.success('WhatsApp connected. New chats will appear in your Inbox.'),
        onError: (e) => toast.error(errorMessage(e)),
      });
    } catch (e) {
      toast.error(errorMessage(e));
    }
  };

  const onTestNumber = () =>
    testNumber.mutate(undefined, {
      onSuccess: () => toast.success('Test number connected. Message it from one of the allowed phones.'),
      onError: (e) => toast.error(errorMessage(e)),
    });

  const onSync = () =>
    sync.mutate(undefined, {
      onSuccess: () => toast.success('Importing your phone-app chats. They’ll appear in the Inbox over the next few minutes.'),
      onError: (e) => toast.error(errorMessage(e)),
    });

  const onDisconnect = () => {
    if (!window.confirm('Disconnect WhatsApp? New chats will stop arriving in the Inbox. Past chats are kept.')) return;
    disconnect.mutate(undefined, { onSuccess: () => toast.success('WhatsApp disconnected.'), onError: (e) => toast.error(errorMessage(e)) });
  };

  return (
    <Card>
      <CardHeader className="flex flex-row items-start gap-3">
        <IconTile icon={MessagesSquare} tone="emerald" size="lg" solid={c.connected} />
        <div className="flex-1 space-y-1">
          <CardTitle>WhatsApp Business inbox</CardTitle>
          <CardDescription>
            Connect your WhatsApp Business number to see and answer customer chats here, as a team, with the tour and ad they came from.
            The AI assistant and follow-ups need this connection.
          </CardDescription>
        </div>
      </CardHeader>
      <CardContent className="space-y-4">
        {c.connected ? (
          <>
            <div className="flex flex-wrap items-center gap-2 text-sm">
              <ToneBadge tone="emerald" icon={CheckCircle2}>Connected</ToneBadge>
              <span className="font-medium tabular-nums">{c.displayPhoneNumber}</span>
              {c.verifiedName && <span className="text-muted-foreground">· {c.verifiedName}</span>}
              {c.mode && <ToneBadge tone="sky" icon={c.mode === 'Coexistence' ? Smartphone : undefined}>{MODE_LABEL[c.mode]}</ToneBadge>}
              {c.connectedAt && <span className="text-muted-foreground">since {date.format(new Date(c.connectedAt))}</span>}
            </div>
            {c.lastError && (
              <Alert>
                <TriangleAlert className="size-4" />
                <AlertDescription>{c.lastError}</AlertDescription>
              </Alert>
            )}
            <div className="flex flex-wrap gap-2">
              <Link href="/inbox" className={buttonVariants({ variant: 'soft' })}>
                <Inbox className="size-4" /> Open inbox
              </Link>
              {isOwner && c.canSyncPhoneApp && (
                <Button variant="outline" disabled={busy} onClick={onSync}>
                  {sync.isPending ? <Loader2 className="size-4 animate-spin" /> : <History className="size-4" />} Import phone-app chats
                </Button>
              )}
              {isOwner && (
                <Button variant="ghost" className="text-muted-foreground hover:text-destructive" disabled={busy} onClick={onDisconnect}>
                  <Unplug className="size-4" /> Disconnect
                </Button>
              )}
            </div>
          </>
        ) : (
          <>
            {c.lastError && (
              <Alert>
                <TriangleAlert className="size-4" />
                <AlertDescription>{c.lastError}</AlertDescription>
              </Alert>
            )}
            {!c.signupAvailable && !c.testNumberAvailable && (
              <p className="text-sm text-muted-foreground">
                Connecting WhatsApp Business isn’t set up on this server yet. Once it is, you’ll connect with your Facebook login here.
              </p>
            )}
            {isOwner && (c.signupAvailable || c.testNumberAvailable) && (
              <div className="flex flex-wrap gap-2">
                {c.signupAvailable && (
                  <Button variant="ai" disabled={busy} onClick={onConnect}>
                    {signup.isPending ? <Loader2 className="size-4 animate-spin" /> : <PlugZap className="size-4" />} Connect WhatsApp Business
                  </Button>
                )}
                {c.testNumberAvailable && (
                  <Button variant="outline" disabled={busy} onClick={onTestNumber}>
                    {testNumber.isPending ? <Loader2 className="size-4 animate-spin" /> : <Smartphone className="size-4" />} Connect test number
                  </Button>
                )}
              </div>
            )}
            {c.signupAvailable && (
              <p className="text-xs text-muted-foreground">
                You can keep using the WhatsApp Business app on your phone: pick that option in the Facebook window and both stay in sync.
              </p>
            )}
          </>
        )}
      </CardContent>
    </Card>
  );
}
