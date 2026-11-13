namespace TravelApp.Domain.Users;

/// <summary>What a team member may do in their agency.</summary>
public enum TeamRole
{
    /// <summary>Everything, including the team itself (invites, roles, removal).</summary>
    Owner,
    /// <summary>Creates, edits, publishes and spends; can't manage the team.</summary>
    Editor,
    /// <summary>Reviews: reads everything, edits captions, saves drafts and requests revisions. Can't publish or spend.</summary>
    Reviewer,
}

public static class TeamRoleRules
{
    /// <summary>Create/delete content, upload media, change settings and connections.</summary>
    public static bool CanEdit(this TeamRole role) => role is TeamRole.Owner or TeamRole.Editor;

    /// <summary>Publish or schedule posts and create (paused) ads.</summary>
    public static bool CanPublish(this TeamRole role) => role is TeamRole.Owner or TeamRole.Editor;

    public static bool CanManageTeam(this TeamRole role) => role is TeamRole.Owner;

    /// <summary>Review actions: caption edits, saving drafts, revision requests.</summary>
    public static bool CanReview(this TeamRole role) => true;
}
