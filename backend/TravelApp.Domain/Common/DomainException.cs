namespace TravelApp.Domain.Common;

/// <summary>A business rule was violated. Surfaced to API clients as 409 Conflict.</summary>
public class DomainException(string message) : Exception(message);
