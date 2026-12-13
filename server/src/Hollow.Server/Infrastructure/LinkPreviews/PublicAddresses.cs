using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace Hollow.Server.Infrastructure.LinkPreviews;

/// <summary>
/// Keeps link previews from reaching the server's own network: connections go only to public internet addresses.
/// The host name is resolved here and the connection made to the addresses that were checked, so a name can't
/// resolve to a public address for the check and to a private one for the connection.
/// </summary>
public static class PublicAddresses
{
    /// <summary>
    /// Connects to the host of the request if all of its addresses are public, for
    /// <see cref="SocketsHttpHandler.ConnectCallback"/>.
    /// </summary>
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, ct);
        if (addresses.Length == 0 || !addresses.All(IsPublic))
        {
            throw new HttpRequestException($"{host} is not a public internet address.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Whether the address is on the public internet: not this machine, a private or shared network, link-local,
    /// multicast, reserved for documentation, or IPv6 that carries an IPv4 address.
    /// </summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        Span<byte> b = stackalloc byte[16];
        if (!address.TryWriteBytes(b, out var length))
        {
            return false;
        }

        if (length == 4)
        {
            return !(b[0] is 0 or 10 or 127 or >= 224
                || (b[0] == 100 && (b[1] & 0xC0) == 64)          // 100.64.0.0/10, shared address space
                || (b[0] == 169 && b[1] == 254)                   // link-local, cloud metadata
                || (b[0] == 172 && (b[1] & 0xF0) == 16)           // 172.16.0.0/12
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 192 && b[1] == 0 && b[2] is 0 or 2)   // IETF protocol assignments, documentation
                || (b[0] == 192 && b[1] == 88 && b[2] == 99)      // 6to4 relays
                || (b[0] == 198 && (b[1] & 0xFE) == 18)           // benchmarking
                || (b[0] == 198 && b[1] == 51 && b[2] == 100)
                || (b[0] == 203 && b[1] == 0 && b[2] == 113));
        }

        // Only global unicast (2000::/3), without documentation, 6to4 and Teredo, which carry or reach IPv4.
        return (b[0] & 0xE0) == 0x20
            && !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8)
            && !(b[0] == 0x20 && b[1] == 0x02)
            && !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0 && b[3] == 0);
    }
}
