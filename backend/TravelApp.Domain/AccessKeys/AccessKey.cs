using System.Security.Cryptography;
using System.Text;
using TravelApp.Domain.Common;
using TravelApp.Domain.Users;

namespace TravelApp.Domain.AccessKeys;

/// <summary>What a connected tool (Claude, Cursor, Codex…) may do with a key. Always capped by the person's role.</summary>
[Flags]
public enum AccessScopes
{
    None = 0,
    /// <summary>See tours, media, brand kit, samples, posts and campaigns (every key has it).</summary>
    Read = 1,
    /// <summary>Upload media, create tours, make and edit drafts.</summary>
    Drafts = 2,
    /// <summary>Schedule posts for later (Owner grants it).</summary>
    Schedule = 4,
    /// <summary>Publish posts right away (Owner grants it).</summary>
    Publish = 8,
}

/// <summary>
/// A personal access key for a connected AI tool. The key acts as the person who created it, never
/// with more rights than their role. Only a hash is stored; the key itself is shown once.
/// Format: <c>tp_</c> + 8-character id + <c>_</c> + secret.
/// </summary>
public sealed class AccessKey : Entity
{
    public const string KeyPrefix = "tp_";
    public const int MaxNameLength = 60;
    public static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(1);

    private AccessKey() { }

    public Guid AgencyId { get; private set; }
    public Guid UserId { get; private set; }
    /// <summary>What the key is for, e.g. "Claude on Ayesha's laptop"; shown on drafts the tool makes.</summary>
    public string Name { get; private set; } = null!;
    /// <summary>The visible start of the key ("tp_ab12cd34") to tell keys apart.</summary>
    public string Prefix { get; private set; } = null!;
    /// <summary>SHA-256 of the whole key, lowercase hex.</summary>
    public string SecretHash { get; private set; } = null!;
    public AccessScopes Scopes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? LastUsedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public Guid? RevokedByUserId { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && (ExpiresAt is null || ExpiresAt > now);

    /// <summary>The scopes a person with this role may give a key.</summary>
    public static AccessScopes AllowedFor(TeamRole role) => role switch
    {
        TeamRole.Owner => AccessScopes.Read | AccessScopes.Drafts | AccessScopes.Schedule | AccessScopes.Publish,
        TeamRole.Editor => AccessScopes.Read | AccessScopes.Drafts,
        _ => AccessScopes.Read,
    };

    /// <summary>Creates a key; returns it with the only copy of the secret.</summary>
    public static (AccessKey Key, string Secret) Issue(Guid agencyId, Guid userId, TeamRole role, string name, AccessScopes scopes,
        DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        var cleanName = (name ?? string.Empty).Trim();
        if (cleanName.Length == 0) throw new DomainException("Give the key a name, e.g. \"Claude on my laptop\".");
        if (cleanName.Length > MaxNameLength) throw new DomainException($"Keep the name under {MaxNameLength} characters.");
        if (expiresAt is { } e && e <= now) throw new DomainException("Choose an expiry date in the future.");

        var wanted = scopes | AccessScopes.Read;
        var notAllowed = wanted & ~AllowedFor(role);
        if (notAllowed != AccessScopes.None)
            throw new DomainException(notAllowed.HasFlag(AccessScopes.Drafts)
                ? "Reviewers can create read-only keys only."
                : "Only the agency owner can let a key schedule or publish posts.");

        var id = RandomString(8);
        var secret = $"{KeyPrefix}{id}_{RandomString(40)}";
        var key = new AccessKey
        {
            AgencyId = agencyId,
            UserId = userId,
            Name = cleanName,
            Prefix = $"{KeyPrefix}{id}",
            SecretHash = Hash(secret),
            Scopes = wanted,
            CreatedAt = now,
            ExpiresAt = expiresAt,
        };
        return (key, secret);
    }

    public void Revoke(Guid byUserId, DateTimeOffset now)
    {
        if (RevokedAt is not null) return;
        RevokedAt = now;
        RevokedByUserId = byUserId;
    }

    /// <summary>Records use, at most once a minute (keeps writes off the hot path).</summary>
    public bool Touch(DateTimeOffset now)
    {
        if (LastUsedAt is { } last && now - last < TouchInterval) return false;
        LastUsedAt = now;
        return true;
    }

    /// <summary>True when the text has the shape of an access key (cheap check before any lookup).</summary>
    public static bool LooksLikeKey(string? value) =>
        value is { Length: > 20 and < 100 } && value.StartsWith(KeyPrefix, StringComparison.Ordinal) && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    public static string Hash(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private const string Alphabet = "abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private static string RandomString(int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
}

/// <summary>Something a connected tool changed (shown under Settings → Connected tools).</summary>
public sealed class AccessKeyActivity : Entity
{
    public const int MaxActionLength = 120;

    private AccessKeyActivity() { }

    public Guid AgencyId { get; private set; }
    public Guid AccessKeyId { get; private set; }
    /// <summary>"POST /media", "PUT /posts/{id}"…: the request, by route.</summary>
    public string Action { get; private set; } = null!;
    public Guid? TargetId { get; private set; }
    public int StatusCode { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static AccessKeyActivity Record(Guid agencyId, Guid accessKeyId, string action, Guid? targetId, int statusCode, DateTimeOffset at) => new()
    {
        AgencyId = agencyId,
        AccessKeyId = accessKeyId,
        Action = action.Length > MaxActionLength ? action[..MaxActionLength] : action,
        TargetId = targetId,
        StatusCode = statusCode,
        At = at,
    };
}
