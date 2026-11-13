using TravelApp.Domain.Common;

namespace TravelApp.Domain.Users;

/// <summary>
/// An agency team member. Credentials live in the Identity store, which shares this entity's Id;
/// the domain only knows who the user is, which agency they belong to and their role there.
/// </summary>
public sealed class User : Entity
{
    private User() { }

    public Guid AgencyId { get; private set; }
    public string Email { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public TeamRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>
    /// Removed members keep their row (their campaigns reference them) but can't sign in or call
    /// the API. A new invitation to the same email reactivates them.
    /// </summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    public bool IsActive => RemovedAt is null;

    public static User Create(Guid agencyId, string email, string fullName, DateTimeOffset now, TeamRole role = TeamRole.Owner)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new DomainException("Your name is required.");
        return new User
        {
            AgencyId = agencyId,
            Email = email.Trim().ToLowerInvariant(),
            FullName = fullName.Trim(),
            Role = role,
            CreatedAt = now,
        };
    }

    public void Rename(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("Your name is required.");
        FullName = fullName.Trim();
    }

    public void ChangeRole(TeamRole role)
    {
        EnsureActive();
        Role = role;
    }

    public void Remove(DateTimeOffset now)
    {
        EnsureActive();
        RemovedAt = now;
    }

    /// <summary>A removed member accepted a new invitation.</summary>
    public void Reactivate(string fullName, TeamRole role)
    {
        if (IsActive) throw new DomainException("This member is already active.");
        Rename(fullName);
        Role = role;
        RemovedAt = null;
    }

    private void EnsureActive()
    {
        if (!IsActive) throw new DomainException("This person is no longer on the team.");
    }
}
