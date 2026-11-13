namespace TravelApp.Application.Common.Interfaces;

/// <summary>The authenticated caller. Accessing a property without a valid token throws 401.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }
    Guid AgencyId { get; }
}
