using TravelApp.Domain.Common;

namespace TravelApp.Domain.Users;

/// <summary>
/// An invitation to join an agency's team. Only a SHA-256 hash of the secret link token is stored,
/// so a database leak doesn't hand out working invite links.
/// </summary>
public sealed class Invitation : Entity
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private Invitation() { }

    public Guid AgencyId { get; private set; }
    public string Email { get; private set; } = null!;
    public TeamRole Role { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public Guid InvitedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public static Invitation Create(Guid agencyId, string email, TeamRole role, string tokenHash, Guid invitedByUserId, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(email)) throw new DomainException("An email is required.");
        if (string.IsNullOrWhiteSpace(tokenHash)) throw new DomainException("This invitation link is incomplete. Create a new invitation.");
        return new Invitation
        {
            AgencyId = agencyId,
            Email = email.Trim().ToLowerInvariant(),
            Role = role,
            TokenHash = tokenHash,
            InvitedByUserId = invitedByUserId,
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
        };
    }

    public bool IsPending(DateTimeOffset now) => AcceptedAt is null && RevokedAt is null && ExpiresAt > now;

    public void Accept(DateTimeOffset now)
    {
        if (!IsPending(now))
            throw new DomainException(AcceptedAt is not null ? "This invitation was already used."
                : RevokedAt is not null ? "This invitation was withdrawn."
                : "This invitation has expired. Ask for a new one.");
        AcceptedAt = now;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (AcceptedAt is not null) throw new DomainException("This invitation was already accepted.");
        RevokedAt ??= now;
    }
}
