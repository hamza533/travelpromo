'use client';

import { Check, Copy, Crown, Eye, MailPlus, PencilRuler, Trash2, UserMinus, Users, type LucideIcon } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { toast } from 'sonner';
import { NativeSelect } from '@/components/native-select';
import { ToneBadge } from '@/components/tone-badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Field, FieldDescription, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { ApiError, errorMessage } from '@/lib/api-client';
import type { Tone } from '@/lib/tones';
import { ROLE_INFO, useChangeRole, useInvite, useRemoveMember, useRevokeInvitation, useTeam, type CreatedInvitation, type TeamRole } from '../api';

const ROLE_STYLE: Record<TeamRole, { tone: Tone; icon: LucideIcon }> = {
  Owner: { tone: 'amber', icon: Crown },
  Editor: { tone: 'teal', icon: PencilRuler },
  Reviewer: { tone: 'sky', icon: Eye },
};
const ROLES: TeamRole[] = ['Owner', 'Editor', 'Reviewer'];
const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' });

export function RoleBadge({ role }: { role: TeamRole }) {
  return (
    <ToneBadge tone={ROLE_STYLE[role].tone} icon={ROLE_STYLE[role].icon}>
      {ROLE_INFO[role].label}
    </ToneBadge>
  );
}

export function TeamSettings() {
  const team = useTeam();
  if (team.isPending) return <Skeleton className="h-80 w-full" />;
  if (team.isError) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{errorMessage(team.error)}</AlertDescription>
      </Alert>
    );
  }
  const owner = team.data.yourRole === 'Owner';

  return (
    <div className="space-y-6">
      {owner ? (
        <InviteCard />
      ) : (
        <Alert>
          <AlertDescription>
            You’re a <strong>{team.data.yourRole}</strong>. Only owners can invite people or change roles.
          </AlertDescription>
        </Alert>
      )}

      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <Users className="size-4 text-orange-500" /> Members
          </CardTitle>
          <CardDescription>Everyone who can sign in to this agency.</CardDescription>
        </CardHeader>
        <CardContent className="divide-y p-0">
          {team.data.members.map((m) => (
            <MemberRow key={m.userId} member={m} editable={owner} />
          ))}
        </CardContent>
      </Card>

      {team.data.invitations.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Pending invitations</CardTitle>
            <CardDescription>Links stay valid for 7 days.</CardDescription>
          </CardHeader>
          <CardContent className="divide-y p-0">
            {team.data.invitations.map((i) => (
              <InvitationRow key={i.id} invitation={i} editable={owner} />
            ))}
          </CardContent>
        </Card>
      )}

      <Card>
        <CardHeader>
          <CardTitle>What each role can do</CardTitle>
        </CardHeader>
        <CardContent className="grid gap-3 sm:grid-cols-3">
          {ROLES.map((role) => (
            <div key={role} className="space-y-1.5 rounded-xl border p-3">
              <RoleBadge role={role} />
              <p className="text-sm text-muted-foreground">{ROLE_INFO[role].description}</p>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  );
}

function InviteCard() {
  const invite = useInvite();
  const [email, setEmail] = useState('');
  const [role, setRole] = useState<TeamRole>('Editor');
  const [created, setCreated] = useState<CreatedInvitation | null>(null);
  const [copied, setCopied] = useState(false);
  const emailError = invite.error instanceof ApiError ? invite.error.fieldErrors.email?.[0] : undefined;

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    invite.mutate(
      { email: email.trim(), role },
      {
        onSuccess: (result) => {
          setCreated(result);
          setCopied(false);
          setEmail('');
          toast.success(result.emailSent ? `Invitation emailed to ${result.invitation.email}.` : 'Invitation created. Share the link below.');
        },
        onError: (err) => !(err instanceof ApiError && err.fieldErrors.email) && toast.error(errorMessage(err)),
      },
    );
  };

  const copy = async (url: string) => {
    await navigator.clipboard.writeText(url);
    setCopied(true);
  };

  return (
    <Card className="border-orange-200 dark:border-orange-400/30">
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <MailPlus className="size-4 text-orange-500" /> Invite a teammate
        </CardTitle>
        <CardDescription>They get an email with a link to set their name and password.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <form method="post" onSubmit={onSubmit} noValidate className="grid gap-3 sm:grid-cols-[1fr_12rem_auto] sm:items-end">
          <Field data-invalid={!!emailError}>
            <FieldLabel htmlFor="invite-email">Email</FieldLabel>
            <Input id="invite-email" type="email" required value={email} onChange={(e) => setEmail(e.target.value)} placeholder="sara@youragency.com" aria-invalid={!!emailError} />
          </Field>
          <Field>
            <FieldLabel htmlFor="invite-role">Role</FieldLabel>
            <NativeSelect id="invite-role" value={role} onChange={(e) => setRole(e.target.value as TeamRole)}>
              {ROLES.map((r) => (
                <option key={r} value={r}>
                  {ROLE_INFO[r].label}
                </option>
              ))}
            </NativeSelect>
          </Field>
          <Button type="submit" className="bg-orange-500 text-white hover:bg-orange-600" disabled={invite.isPending || !email.trim()}>
            <MailPlus className="size-4" /> {invite.isPending ? 'Inviting…' : 'Send invite'}
          </Button>
        </form>
        {emailError && <p className="text-sm text-destructive">{emailError}</p>}
        <FieldDescription>{ROLE_INFO[role].description}.</FieldDescription>

        {created && (
          <div className="space-y-2 rounded-xl bg-orange-50 p-3 text-sm dark:bg-orange-400/10">
            <p>
              {created.emailSent ? 'Email sent. ' : 'Email could not be sent. '}You can also share this one-time link with{' '}
              <strong>{created.invitation.email}</strong>:
            </p>
            <div className="flex gap-2">
              <Input readOnly value={created.inviteUrl} className="bg-background font-mono text-xs" aria-label="Invitation link" onFocus={(e) => e.target.select()} />
              <Button type="button" variant="outline" onClick={() => copy(created.inviteUrl)}>
                {copied ? <Check className="size-4 text-emerald-500" /> : <Copy className="size-4" />} {copied ? 'Copied' : 'Copy'}
              </Button>
            </div>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

function MemberRow({ member, editable }: { member: { userId: string; email: string; fullName: string; role: TeamRole; isYou: boolean; joinedAt: string }; editable: boolean }) {
  const changeRole = useChangeRole();
  const remove = useRemoveMember();

  const onRole = (role: TeamRole) =>
    changeRole.mutate({ userId: member.userId, role }, { onSuccess: () => toast.success(`${member.fullName} is now ${ROLE_INFO[role].label.toLowerCase()}.`), onError: (e) => toast.error(errorMessage(e)) });
  const onRemove = () => {
    if (!window.confirm(`Remove ${member.fullName} from the team? They lose access right away; their work stays.`)) return;
    remove.mutate(member.userId, { onSuccess: () => toast.success(`${member.fullName} was removed.`), onError: (e) => toast.error(errorMessage(e)) });
  };

  return (
    <div className="flex flex-wrap items-center gap-3 px-6 py-3">
      <span className="flex size-9 shrink-0 items-center justify-center rounded-full bg-linear-to-br from-violet-500 to-sky-500 text-sm font-semibold text-white uppercase">
        {member.fullName[0]}
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-medium">
          {member.fullName} {member.isYou && <span className="text-muted-foreground">(you)</span>}
        </p>
        <p className="truncate text-xs text-muted-foreground">
          {member.email} · joined {dateFormat.format(new Date(member.joinedAt))}
        </p>
      </div>
      {editable ? (
        <NativeSelect
          aria-label={`Role of ${member.fullName}`}
          className="w-36"
          value={member.role}
          disabled={changeRole.isPending}
          onChange={(e) => onRole(e.target.value as TeamRole)}
        >
          {ROLES.map((r) => (
            <option key={r} value={r}>
              {ROLE_INFO[r].label}
            </option>
          ))}
        </NativeSelect>
      ) : (
        <RoleBadge role={member.role} />
      )}
      {editable && (
        <Button variant="ghost" size="icon-sm" aria-label={`Remove ${member.fullName}`} className="text-muted-foreground hover:text-destructive" disabled={remove.isPending} onClick={onRemove}>
          <UserMinus className="size-4" />
        </Button>
      )}
    </div>
  );
}

function InvitationRow({ invitation, editable }: { invitation: { id: string; email: string; role: TeamRole; invitedBy: string; expiresAt: string }; editable: boolean }) {
  const revoke = useRevokeInvitation();
  return (
    <div className="flex flex-wrap items-center gap-3 px-6 py-3">
      <span className="flex size-9 shrink-0 items-center justify-center rounded-full bg-muted">
        <MailPlus className="size-4 text-muted-foreground" />
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-medium">{invitation.email}</p>
        <p className="truncate text-xs text-muted-foreground">
          Invited by {invitation.invitedBy} · expires {dateFormat.format(new Date(invitation.expiresAt))}
        </p>
      </div>
      <RoleBadge role={invitation.role} />
      {editable && (
        <Button
          variant="ghost"
          size="icon-sm"
          aria-label={`Withdraw the invitation to ${invitation.email}`}
          className="text-muted-foreground hover:text-destructive"
          disabled={revoke.isPending}
          onClick={() => revoke.mutate(invitation.id, { onSuccess: () => toast.success('Invitation withdrawn.'), onError: (e) => toast.error(errorMessage(e)) })}
        >
          <Trash2 className="size-4" />
        </Button>
      )}
    </div>
  );
}
