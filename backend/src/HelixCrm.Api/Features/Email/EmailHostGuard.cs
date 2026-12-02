using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;

namespace HelixCrm.Api.Features.Email;

/// <summary>Thrown when a mailbox points at a network the server must not dial.</summary>
public sealed class EmailHostBlockedException()
    : Exception("The configured mail server address is not allowed.");

/// <summary>
/// Refuses to connect to loopback, private, link-local and other non-public addresses.
/// Without this, a mailbox host is an SSRF primitive that can reach the database
/// container or scan internal ports. Set <c>Email:AllowPrivateHosts</c> for a local
/// mail relay that is deliberately on a private network.
/// </summary>
public class EmailHostGuard(IConfiguration configuration, ILogger<EmailHostGuard> logger)
{
    private static readonly TimeSpan DnsTimeout = TimeSpan.FromSeconds(5);
    private readonly bool _allowPrivateHosts = configuration.GetValue("Email:AllowPrivateHosts", false);

    /// <summary>
    /// Fail-fast check used before queue work. Unresolvable names pass here; the
    /// transport's own <see cref="ResolveAllowedAsync"/> call will then fail the connect.
    /// </summary>
    public virtual async Task EnsureAllowedAsync(string? host, CancellationToken ct = default)
    {
        try
        {
            await ResolveAllowedAsync(host, ct);
        }
        catch (Exception ex) when (ex is SocketException or ArgumentException or TimeoutException)
        {
            logger.LogDebug(ex, "Could not resolve email host {Host}.", host);
        }
    }

    /// <summary>
    /// Resolves <paramref name="host"/> once and returns the vetted addresses, so the caller
    /// can dial exactly those. Letting the mail client resolve the name again would reopen
    /// a DNS-rebinding window: public on the check, private on the connect.
    /// Returns <c>null</c> when no pinning applies (private hosts allowed, or no host).
    /// </summary>
    public virtual async Task<IPAddress[]?> ResolveAllowedAsync(string? host, CancellationToken ct = default)
    {
        if (_allowPrivateHosts) return null;

        var name = Normalize(host);
        if (name.Length == 0) return null; // The connector reports a missing host itself.

        IPAddress[] addresses = IPAddress.TryParse(name, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(name, ct).WaitAsync(DnsTimeout, ct);

        if (addresses.Length == 0)
            throw new SocketException((int)SocketError.HostNotFound);

        if (!addresses.Any(IsBlocked)) return addresses;

        logger.LogWarning(
            "Blocked email connection to {Host}, which resolves to {Addresses}. " +
            "Set Email:AllowPrivateHosts=true only if a private mail relay is intended.",
            name, string.Join(", ", addresses.Select(a => a.ToString())));
        throw new EmailHostBlockedException();
    }

    internal static string Normalize(string? host)
    {
        var value = (host ?? "").Trim();
        if (value.StartsWith('[') && value.EndsWith(']')) value = value[1..^1];
        var zone = value.IndexOf('%');
        return zone > 0 ? value[..zone] : value;
    }

    internal static bool IsBlocked(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address)) return true;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] switch
            {
                0 => true,                                     // 0.0.0.0/8 "this network"
                10 => true,                                    // RFC 1918
                100 when b[1] is >= 64 and <= 127 => true,     // 100.64.0.0/10 CGNAT
                127 => true,                                   // loopback
                169 when b[1] == 254 => true,                  // 169.254.0.0/16 link-local
                172 when b[1] is >= 16 and <= 31 => true,      // RFC 1918
                192 when b[1] == 0 && b[2] is 0 or 2 => true,  // 192.0.0.0/24, TEST-NET-1
                192 when b[1] == 88 && b[2] == 99 => true,     // 192.88.99.0/24 6to4 relay
                192 when b[1] == 168 => true,                  // RFC 1918
                198 when b[1] is 18 or 19 => true,             // 198.18.0.0/15 benchmarking
                198 when b[1] == 51 && b[2] == 100 => true,    // TEST-NET-2
                203 when b[1] == 0 && b[2] == 113 => true,     // TEST-NET-3
                >= 224 => true,                                // multicast 224/4, reserved 240/4, broadcast
                _ => false
            };
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast) return true;
            if (address.IsIPv6Teredo) return true;
            if (address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.IPv6None)) return true;

            var b = address.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC) return true;                        // fc00::/7 unique local
            if (b[0] == 0xFE && (b[1] & 0xC0) == 0xC0) return true;        // fec0::/10 site local
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8) return true; // 2001:db8::/32
            if (b[0] == 0x20 && b[1] == 0x02) return true;                 // 2002::/16 6to4
            if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xFF && b[3] == 0x9B && b[4..12].All(x => x == 0))
                return IsBlocked(new IPAddress(b[12..]));                   // 64:ff9b::/96 NAT64 wraps an IPv4 target
            return false;
        }

        return true;
    }
}
