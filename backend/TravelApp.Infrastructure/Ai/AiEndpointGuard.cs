using System.Net;
using System.Net.Sockets;

namespace TravelApp.Infrastructure.Ai;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>
    /// Development only: lets a custom AI address point at this machine or a private network (for
    /// a model running locally). Off in production, where such an address could reach internal services.
    /// </summary>
    public bool AllowPrivateEndpoints { get; init; }
}

/// <summary>
/// Keeps agency-supplied AI addresses on the public internet: checked when saved, and again for
/// every connection (DNS can change after the check), so a "custom AI service" can't be used to
/// reach the database, the automation or cloud metadata from inside our network.
/// </summary>
internal static class AiEndpointGuard
{
    public static string? Problem(string baseUrl, bool allowPrivate)
    {
        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return "Enter a full web address, starting with https://";
        if (uri.Scheme != "https" && !allowPrivate)
            return "Use a secure address that starts with https://";
        if (!allowPrivate && (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || (IPAddress.TryParse(uri.Host, out var ip) && IsPrivate(ip)) || !uri.Host.Contains('.')))
            return "This address points to a private network. Use your AI service's public web address.";
        return null;
    }

    public static bool IsPrivate(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.None)) return true;
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal || ip.IsIPv6Multicast;
        var b = ip.GetAddressBytes();
        return b[0] switch
        {
            10 or 127 or 0 => true,
            172 => b[1] is >= 16 and <= 31,
            192 => b[1] == 168 || (b[1] == 0 && b[2] == 0),
            169 => b[1] == 254, // link-local, incl. cloud metadata (169.254.169.254)
            100 => b[1] is >= 64 and <= 127, // carrier-grade NAT
            >= 224 => true, // multicast and reserved
            _ => false,
        };
    }

    /// <summary>The connect step of the AI HttpClient: resolves, refuses private addresses, connects.</summary>
    public static SocketsHttpHandler Handler(bool allowPrivate) => new()
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        ConnectCallback = async (context, cancellationToken) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);
            var allowed = addresses.Where(a => allowPrivate || !IsPrivate(a)).ToArray();
            if (allowed.Length == 0) throw new HttpRequestException($"Refused to connect to {context.DnsEndPoint.Host}: private address.");
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        },
    };
}
