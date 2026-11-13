using Microsoft.AspNetCore.DataProtection;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Infrastructure.Security;

/// <summary>
/// Data Protection wrapper for Meta tokens (AES-256-CBC + HMAC-SHA256, see DependencyInjection).
/// The purpose string isolates these ciphertexts from every other protector in the app; bump the
/// version suffix only together with a re-encryption migration.
/// </summary>
internal sealed class TokenProtector(IDataProtectionProvider provider) : ITokenProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("TravelApp.MetaAccessToken.v1");

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string Unprotect(string protectedValue) => _protector.Unprotect(protectedValue);
}
