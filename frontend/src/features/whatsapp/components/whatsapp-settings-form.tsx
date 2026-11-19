'use client';

import { CheckCircle2, ExternalLink, Link2, Lock, Megaphone, MessageCircle, RotateCcw, Save, Share2, TriangleAlert } from 'lucide-react';
import Link from 'next/link';
import { useState } from 'react';
import { toast } from 'sonner';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button, buttonVariants } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field';
import { IconTile } from '@/components/ui/icon-tile';
import { Skeleton } from '@/components/ui/skeleton';
import { Switch } from '@/components/ui/switch';
import { Textarea } from '@/components/ui/textarea';
import { applyFieldErrors, errorMessage } from '@/lib/api-client';
import { usePermissions } from '@/features/team/api';
import { useUpdateWhatsAppSettings, useWhatsAppSettings, type WhatsAppSettings } from '../api';
import { AssistantCard } from './assistant-card';
import { FollowUpsCard } from './follow-ups-card';
import { ConnectWhatsAppCard } from './connect-whatsapp-card';

const MAX_TEMPLATE = 300;

/** Settings → WhatsApp: each feature can be switched on or off by the agency owner. */
export function WhatsAppSettingsForm() {
  const settings = useWhatsAppSettings();
  const { canManageTeam: isOwner } = usePermissions();

  if (settings.isPending) return <Skeleton className="h-96 w-full" />;
  if (settings.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(settings.error)}</AlertDescription>
      </Alert>
    );
  }
  const s = settings.data;
  // Keyed so the editor restarts from the saved values after a save.
  return (
    <div className="space-y-6">
      <ConnectWhatsAppCard isOwner={isOwner} />
      <AssistantCard isOwner={isOwner} />
      <FollowUpsCard isOwner={isOwner} />
      <Editor key={`${s.linksEnabled}-${s.statusShareEnabled}-${s.linkMessageTemplate}-${s.internationalNumber}-${s.clickToChatAdsEnabled}-${s.adGreeting}`} saved={s} isOwner={isOwner} />
    </div>
  );
}

function Editor({ saved, isOwner }: { saved: WhatsAppSettings; isOwner: boolean }) {
  const [linksEnabled, setLinksEnabled] = useState(saved.linksEnabled);
  const [template, setTemplate] = useState(saved.linkMessageTemplate);
  const [statusShareEnabled, setStatusShareEnabled] = useState(saved.statusShareEnabled);
  const [chatAdsEnabled, setChatAdsEnabled] = useState(saved.clickToChatAdsEnabled);
  const [greeting, setGreeting] = useState(saved.adGreeting ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const update = useUpdateWhatsAppSettings();

  const dirty =
    linksEnabled !== saved.linksEnabled ||
    template !== saved.linkMessageTemplate ||
    statusShareEnabled !== saved.statusShareEnabled ||
    chatAdsEnabled !== saved.clickToChatAdsEnabled ||
    greeting.trim() !== (saved.adGreeting ?? '');
  const disabled = !isOwner || update.isPending;
  const hasNumber = !!saved.internationalNumber;

  const onSave = () => {
    setErrors({});
    update.mutate(
      { linksEnabled, linkMessageTemplate: template.trim(), statusShareEnabled, clickToChatAdsEnabled: chatAdsEnabled, adGreeting: greeting.trim() },
      {
        onSuccess: () => toast.success('WhatsApp settings saved.'),
        onError: (error) => {
          const found: Record<string, string> = {};
          applyFieldErrors(error, (name, e) => (found[name] = e.message), ['linksEnabled', 'linkMessageTemplate', 'statusShareEnabled', 'clickToChatAdsEnabled', 'adGreeting'] as const);
          setErrors(found);
          if (!Object.keys(found).length) toast.error(errorMessage(error));
        },
      },
    );
  };

  return (
    <div className="space-y-6">
      {!isOwner && (
        <Alert>
          <Lock className="size-4" />
          <AlertDescription>Only the agency owner can switch WhatsApp features on or off.</AlertDescription>
        </Alert>
      )}

      <Card>
        <CardHeader className="flex flex-row items-start gap-3">
          <IconTile icon={MessageCircle} tone="emerald" size="lg" />
          <div className="space-y-1">
            <CardTitle>Your WhatsApp number</CardTitle>
            <CardDescription>Customers reach you on this number from chat links.</CardDescription>
          </div>
        </CardHeader>
        <CardContent className="flex flex-wrap items-center justify-between gap-3">
          {hasNumber ? (
            <div className="flex items-center gap-2 text-sm">
              <ToneBadge tone="emerald" icon={CheckCircle2}>Ready</ToneBadge>
              <span className="font-medium tabular-nums">+{saved.internationalNumber}</span>
            </div>
          ) : (
            <div className="flex items-center gap-2 text-sm">
              <ToneBadge tone="amber" icon={TriangleAlert}>Missing</ToneBadge>
              <span className="text-muted-foreground">
                {saved.number ? 'Choose your country so we can turn this number into an international one.' : 'Add your WhatsApp number and country.'}
              </span>
            </div>
          )}
          <Link href="/settings/agency" className={buttonVariants({ variant: 'outline', size: 'sm' })}>
            Change in Agency profile
          </Link>
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="flex flex-row items-start gap-3">
          <IconTile icon={Link2} tone="teal" size="lg" />
          <div className="flex-1 space-y-1">
            <CardTitle>Chat links</CardTitle>
            <CardDescription>
              Adds a tap-to-chat link to Facebook captions and your number to Instagram captions, and a “Copy WhatsApp link” button
              to posts and tours. The message names the tour, so you know what the customer is asking about.
            </CardDescription>
          </div>
          <Switch
            checked={linksEnabled}
            onCheckedChange={(on) => setLinksEnabled(on)}
            disabled={disabled || (!hasNumber && !linksEnabled)}
            aria-label="Chat links"
          />
        </CardHeader>
        <CardContent>
          <FieldGroup>
            {errors.linksEnabled && <FieldError errors={[{ message: errors.linksEnabled }]} />}
            <Field data-invalid={!!errors.linkMessageTemplate}>
              <div className="flex items-center justify-between gap-2">
                <FieldLabel htmlFor="linkMessageTemplate">Message the chat opens with</FieldLabel>
                {template !== saved.defaultLinkMessageTemplate && (
                  <Button type="button" variant="ghost" size="sm" disabled={disabled} onClick={() => setTemplate(saved.defaultLinkMessageTemplate)}>
                    <RotateCcw className="size-3.5" /> Default
                  </Button>
                )}
              </div>
              <Textarea
                id="linkMessageTemplate"
                rows={2}
                maxLength={MAX_TEMPLATE}
                value={template}
                disabled={disabled}
                aria-invalid={!!errors.linkMessageTemplate}
                onChange={(e) => setTemplate(e.target.value)}
              />
              <FieldDescription>
                {'{agency}'} becomes your agency name, {'{tour}'} the tour and {'{ref}'} a short tour code. {template.length}/{MAX_TEMPLATE}
              </FieldDescription>
              <FieldError errors={[errors.linkMessageTemplate ? { message: errors.linkMessageTemplate } : undefined]} />
            </Field>
            {saved.previewUrl && (
              <div className="rounded-xl border bg-emerald-50/60 p-3 text-sm dark:bg-emerald-950/20">
                <p className="text-xs font-medium tracking-wide text-emerald-700 uppercase dark:text-emerald-400">Preview (saved message)</p>
                <p className="mt-1">{saved.previewMessage}</p>
                <a href={saved.previewUrl} target="_blank" rel="noreferrer" className="mt-2 inline-flex items-center gap-1 text-emerald-700 underline-offset-2 hover:underline dark:text-emerald-400">
                  Try the link <ExternalLink className="size-3.5" />
                </a>
              </div>
            )}
          </FieldGroup>
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="flex flex-row items-start gap-3">
          <IconTile icon={Share2} tone="sky" size="lg" />
          <div className="flex-1 space-y-1">
            <CardTitle>Share to WhatsApp Status</CardTitle>
            <CardDescription>
              Adds a “Share to WhatsApp Status” button to Stories and Reels. On a phone it opens WhatsApp’s share sheet; on a computer it
              downloads the file so you can post it from your phone.
            </CardDescription>
          </div>
          <Switch checked={statusShareEnabled} onCheckedChange={(on) => setStatusShareEnabled(on)} disabled={disabled} aria-label="Share to WhatsApp Status" />
        </CardHeader>
      </Card>

      <Card>
        <CardHeader className="flex flex-row items-start gap-3">
          <IconTile icon={Megaphone} tone="coral" size="lg" />
          <div className="flex-1 space-y-1">
            <CardTitle>WhatsApp chat ads</CardTitle>
            <CardDescription>
              Adds “Get WhatsApp chats” as an ad goal when you publish. The ad’s button opens a WhatsApp chat with you, already
              filled in with the tour the customer saw. Your Facebook Page needs your WhatsApp number linked (Page settings → WhatsApp).
            </CardDescription>
          </div>
          <Switch
            checked={chatAdsEnabled}
            onCheckedChange={(on) => setChatAdsEnabled(on)}
            disabled={disabled || (!hasNumber && !chatAdsEnabled)}
            aria-label="WhatsApp chat ads"
          />
        </CardHeader>
        <CardContent>
          <FieldGroup>
            {errors.clickToChatAdsEnabled && <FieldError errors={[{ message: errors.clickToChatAdsEnabled }]} />}
            <Field data-invalid={!!errors.adGreeting}>
              <FieldLabel htmlFor="adGreeting">Greeting customers see first</FieldLabel>
              <Textarea
                id="adGreeting"
                rows={2}
                maxLength={MAX_TEMPLATE}
                value={greeting}
                placeholder={saved.defaultAdGreeting}
                disabled={disabled}
                aria-invalid={!!errors.adGreeting}
                onChange={(e) => setGreeting(e.target.value)}
              />
              <FieldDescription>Leave it empty to use the suggestion shown. {greeting.length}/{MAX_TEMPLATE}</FieldDescription>
              <FieldError errors={[errors.adGreeting ? { message: errors.adGreeting } : undefined]} />
            </Field>
          </FieldGroup>
        </CardContent>
      </Card>

      {isOwner && (
        <Button onClick={onSave} disabled={!dirty || update.isPending}>
          <Save className="size-4" />
          {update.isPending ? 'Saving…' : 'Save WhatsApp settings'}
        </Button>
      )}
    </div>
  );
}
