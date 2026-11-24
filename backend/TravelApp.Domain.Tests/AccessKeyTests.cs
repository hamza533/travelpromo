using TravelApp.Domain.AccessKeys;
using TravelApp.Domain.Common;
using TravelApp.Domain.Users;

namespace TravelApp.Domain.Tests;

public sealed class AccessKeyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Agency = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();

    private static (AccessKey Key, string Secret) Issue(TeamRole role = TeamRole.Owner, AccessScopes scopes = AccessScopes.Drafts, DateTimeOffset? expiresAt = null) =>
        AccessKey.Issue(Agency, User, role, "  Claude on my laptop ", scopes, expiresAt, Now);

    [Fact]
    public void Issue_returns_the_secret_once_and_stores_only_its_hash()
    {
        var (key, secret) = Issue();

        Assert.StartsWith(AccessKey.KeyPrefix, secret);
        Assert.True(AccessKey.LooksLikeKey(secret));
        Assert.StartsWith(key.Prefix, secret);
        Assert.Equal(AccessKey.Hash(secret), key.SecretHash);
        Assert.DoesNotContain(secret[key.Prefix.Length..], key.SecretHash);
        Assert.Equal("Claude on my laptop", key.Name);
        Assert.True(key.Scopes.HasFlag(AccessScopes.Read)); // always readable
    }

    [Fact]
    public void Every_key_is_different()
    {
        var secrets = Enumerable.Range(0, 50).Select(_ => Issue().Secret).ToHashSet();
        Assert.Equal(50, secrets.Count);
    }

    [Theory]
    [InlineData(TeamRole.Owner, AccessScopes.Drafts | AccessScopes.Schedule | AccessScopes.Publish, true)]
    [InlineData(TeamRole.Editor, AccessScopes.Drafts, true)]
    [InlineData(TeamRole.Editor, AccessScopes.Schedule, false)]
    [InlineData(TeamRole.Editor, AccessScopes.Publish, false)]
    [InlineData(TeamRole.Reviewer, AccessScopes.Read, true)]
    [InlineData(TeamRole.Reviewer, AccessScopes.Drafts, false)]
    public void Only_the_owner_grants_scheduling_and_publishing_and_reviewers_only_read(TeamRole role, AccessScopes scopes, bool allowed)
    {
        if (allowed) Assert.Equal(scopes | AccessScopes.Read, Issue(role, scopes).Key.Scopes);
        else Assert.Throws<DomainException>(() => Issue(role, scopes));
    }

    [Fact]
    public void Allowed_scopes_follow_the_role()
    {
        Assert.Equal(AccessScopes.Read | AccessScopes.Drafts | AccessScopes.Schedule | AccessScopes.Publish, AccessKey.AllowedFor(TeamRole.Owner));
        Assert.Equal(AccessScopes.Read | AccessScopes.Drafts, AccessKey.AllowedFor(TeamRole.Editor));
        Assert.Equal(AccessScopes.Read, AccessKey.AllowedFor(TeamRole.Reviewer));
        // An owner's publishing key, capped after they become an editor, keeps only drafts.
        var key = Issue(TeamRole.Owner, AccessScopes.Drafts | AccessScopes.Publish).Key;
        Assert.Equal(AccessScopes.Read | AccessScopes.Drafts, key.Scopes & AccessKey.AllowedFor(TeamRole.Editor));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_name_is_required(string name) =>
        Assert.Throws<DomainException>(() => AccessKey.Issue(Agency, User, TeamRole.Owner, name, AccessScopes.Read, null, Now));

    [Fact]
    public void Long_names_and_past_expiry_are_refused()
    {
        Assert.Throws<DomainException>(() => AccessKey.Issue(Agency, User, TeamRole.Owner, new string('x', 61), AccessScopes.Read, null, Now));
        Assert.Throws<DomainException>(() => Issue(expiresAt: Now));
    }

    [Fact]
    public void Revoked_and_expired_keys_stop_working()
    {
        var (key, _) = Issue(expiresAt: Now.AddDays(30));
        Assert.True(key.IsActive(Now));
        Assert.False(key.IsActive(Now.AddDays(30)));

        var (revoked, _) = Issue();
        revoked.Revoke(User, Now);
        Assert.False(revoked.IsActive(Now));
        Assert.Equal(Now, revoked.RevokedAt);
    }

    [Fact]
    public void Use_is_recorded_at_most_once_a_minute()
    {
        var (key, _) = Issue();
        Assert.True(key.Touch(Now));
        Assert.False(key.Touch(Now.AddSeconds(30)));
        Assert.True(key.Touch(Now.AddMinutes(2)));
        Assert.Equal(Now.AddMinutes(2), key.LastUsedAt);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.x.y", false)]
    [InlineData("tp_short", false)]
    public void Only_well_formed_keys_are_looked_up(string? value, bool expected) =>
        Assert.Equal(expected, AccessKey.LooksLikeKey(value));
}
