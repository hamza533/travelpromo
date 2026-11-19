using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.WhatsApp;
using TravelApp.Infrastructure.Meta;

namespace TravelApp.Infrastructure.Security;

/// <summary>
/// Meta's callbacks (WhatsApp messages): "X-Hub-Signature-256: sha256=&lt;hex HMAC-SHA256 of the raw
/// body, keyed with the app secret&gt;". The address check ("verify token") is a plain shared word.
/// </summary>
public sealed class MetaWebhookSignature(IOptions<MetaOptions> meta, IOptions<WhatsAppOptions> whatsApp)
{
    public const string SignatureHeader = "X-Hub-Signature-256";
    private const string Prefix = "sha256=";

    public bool Verify(string? header, ReadOnlySpan<byte> body)
    {
        var secret = meta.Value.AppSecret;
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(header) || !header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        byte[] given;
        try
        {
            given = Convert.FromHexString(header.AsSpan(Prefix.Length));
        }
        catch (FormatException)
        {
            return false;
        }
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        return CryptographicOperations.FixedTimeEquals(expected, given);
    }

    /// <summary>For tests and the local simulator: the header value Meta would send for this body.</summary>
    public string Sign(ReadOnlySpan<byte> body) =>
        Prefix + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(meta.Value.AppSecret ?? string.Empty), body));

    /// <summary>Meta's one-time address check: echo the challenge when the shared word matches.</summary>
    public bool VerifyToken(string? token)
    {
        var expected = whatsApp.Value.WebhookVerifyToken;
        if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(token)) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(token));
    }
}
