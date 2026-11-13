using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TravelApp.Infrastructure.Workflows;

namespace TravelApp.Infrastructure.Security;

/// <summary>
/// HMAC-SHA256 webhook signatures, shared by the outbound n8n dispatcher and inbound callback check.
/// Signed message: <c>"{unixSeconds}.{rawBody}"</c>; header value: <c>sha256=&lt;lowercase hex&gt;</c>.
/// Including the timestamp bounds replay to <see cref="MaxClockSkew"/>.
/// </summary>
public sealed class WebhookSignature(IOptions<N8nOptions> options, TimeProvider time)
{
    public const string SignatureHeader = "X-TravelApp-Signature";
    public const string TimestampHeader = "X-TravelApp-Timestamp";
    private const string Prefix = "sha256=";
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);

    public (string Timestamp, string Signature) Sign(ReadOnlySpan<byte> body)
    {
        var timestamp = time.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return (timestamp, Compute(timestamp, body));
    }

    public bool Verify(string? timestamp, string? signature, ReadOnlySpan<byte> body)
    {
        if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var unixSeconds))
            return false;
        if ((time.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(unixSeconds)).Duration() > MaxClockSkew)
            return false;
        if (string.IsNullOrEmpty(signature) || !signature.StartsWith(Prefix, StringComparison.Ordinal))
            return false;

        var expected = Encoding.ASCII.GetBytes(Compute(timestamp!, body));
        var actual = Encoding.ASCII.GetBytes(signature.ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private string Compute(string timestamp, ReadOnlySpan<byte> body)
    {
        var key = Encoding.UTF8.GetBytes(options.Value.HmacSecret);
        var header = Encoding.UTF8.GetBytes(timestamp + ".");
        var message = new byte[header.Length + body.Length];
        header.CopyTo(message, 0);
        body.CopyTo(message.AsSpan(header.Length));
        return Prefix + Convert.ToHexStringLower(HMACSHA256.HashData(key, message));
    }
}
