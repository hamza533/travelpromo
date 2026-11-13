namespace TravelApp.Application.Common.Interfaces;

/// <summary>Encrypts secrets (Meta OAuth tokens) for storage at rest.</summary>
public interface ITokenProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedValue);
}
