using TravelApp.Domain.Common;
using TravelApp.Domain.MetaAccounts;
using TravelApp.Domain.Users;

namespace TravelApp.Domain.Tests;

public sealed class TeamTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Roles_gate_editing_publishing_and_team_management()
    {
        Assert.True(TeamRole.Owner.CanManageTeam());
        Assert.False(TeamRole.Editor.CanManageTeam());
        Assert.True(TeamRole.Editor.CanPublish());
        Assert.False(TeamRole.Reviewer.CanPublish());
        Assert.False(TeamRole.Reviewer.CanEdit());
        Assert.True(TeamRole.Reviewer.CanReview());
    }

    [Fact]
    public void Removed_members_are_inactive_until_reactivated()
    {
        var user = User.Create(Guid.NewGuid(), " Sara@Agency.Test ", "Sara", Now, TeamRole.Editor);
        Assert.Equal("sara@agency.test", user.Email);
        Assert.True(user.IsActive);

        user.Remove(Now);
        Assert.False(user.IsActive);
        Assert.Throws<DomainException>(() => user.ChangeRole(TeamRole.Owner));

        user.Reactivate("Sara K", TeamRole.Reviewer);
        Assert.True(user.IsActive);
        Assert.Equal(TeamRole.Reviewer, user.Role);
        Assert.Equal("Sara K", user.FullName);
    }

    [Fact]
    public void Invitations_are_single_use_and_expire()
    {
        var invite = Invitation.Create(Guid.NewGuid(), "New@Agency.Test", TeamRole.Reviewer, "hash", Guid.NewGuid(), Now);
        Assert.Equal("new@agency.test", invite.Email);
        Assert.True(invite.IsPending(Now.AddDays(6)));
        Assert.False(invite.IsPending(Now.AddDays(8)));
        Assert.Throws<DomainException>(() => invite.Accept(Now.AddDays(8)));

        invite.Accept(Now.AddDays(1));
        Assert.Throws<DomainException>(() => invite.Accept(Now.AddDays(1))); // single use
        Assert.Throws<DomainException>(() => invite.Revoke(Now));

        var revoked = Invitation.Create(Guid.NewGuid(), "x@y.test", TeamRole.Editor, "hash2", Guid.NewGuid(), Now);
        revoked.Revoke(Now);
        Assert.False(revoked.IsPending(Now));
    }

    [Fact]
    public void Connect_sessions_only_accept_pages_facebook_returned()
    {
        var session = MetaConnectSession.Start(Guid.NewGuid(), Guid.NewGuid(), "fb1", "Ali", "protected", Now.AddDays(60),
            [new MetaPageOption("111", "Sunrise Tours", "999", "sunrise"), new MetaPageOption("222", "Other", null, null)],
            [new MetaAdAccountOption("act_1", "Main", "PKR")], Now);

        Assert.Throws<DomainException>(() => session.Complete(["333"], null, Now));
        Assert.Throws<DomainException>(() => session.Complete(["111"], "act_9", Now));
        Assert.Throws<DomainException>(() => session.Complete([], null, Now));

        var picked = session.Complete(["111"], "act_1", Now);
        Assert.Equal("Sunrise Tours", Assert.Single(picked).Name);
        Assert.Throws<DomainException>(() => session.Complete(["111"], null, Now)); // used
        Assert.False(MetaConnectSession.Start(Guid.NewGuid(), Guid.NewGuid(), "f", "n", "t", null, [], [], Now).IsUsable(Now.AddHours(1)));
    }

    [Fact]
    public void Revoked_accounts_count_as_expired_until_reconnected()
    {
        var account = MetaAccount.Connect(Guid.NewGuid(), "111", "Sunrise", null, null, "protected", null, Now);
        Assert.False(account.IsTokenExpired(Now));

        account.Revoke("App removed on Facebook", Now);
        Assert.True(account.IsTokenExpired(Now));
        Assert.Equal(string.Empty, account.ProtectedAccessToken);

        account.Refresh("Sunrise", null, null, "new", null, Now);
        Assert.False(account.IsTokenExpired(Now));
        Assert.Null(account.RevokedAt);
    }
}
