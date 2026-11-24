using TravelApp.Domain.AccessKeys;

namespace TravelApp.Application.Common.Interfaces;

/// <summary>The authenticated caller. Accessing a property without a valid token throws 401.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }
    Guid AgencyId { get; }

    /// <summary>The request came from a connected tool with a personal access key (not the app).</summary>
    bool IsAccessKey => AccessKeyId is not null;

    /// <summary>The key's id, when <see cref="IsAccessKey"/>.</summary>
    Guid? AccessKeyId => null;

    /// <summary>The key's name ("Claude on my laptop"), when <see cref="IsAccessKey"/>.</summary>
    string? AccessKeyName => null;

    /// <summary>What the key allows; everything for a signed-in person (their role still applies).</summary>
    AccessScopes KeyScopes => AccessScopes.Read | AccessScopes.Drafts | AccessScopes.Schedule | AccessScopes.Publish;
}
