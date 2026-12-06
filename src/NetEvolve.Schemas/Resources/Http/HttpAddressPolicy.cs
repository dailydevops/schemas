namespace NetEvolve.Schemas.Resources.Http;

using System;
using System.Net;
using System.Net.Sockets;

/// <summary>Classifies the addresses that a resolver refuses unless it is told to allow private networks.</summary>
internal static class HttpAddressPolicy
{
    /// <summary>Returns whether an address is not a public unicast address: loopback, unspecified, private, link-local, shared, benchmarking, multicast, or reserved.</summary>
    /// <param name="address">The address.</param>
    /// <returns><see langword="true"/> when requests to it must be refused by default.</returns>
    internal static bool IsRestricted(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return IsRestrictedV6(address);
        }

        return IsRestrictedV4(address.GetAddressBytes());
    }

    private static bool IsRestrictedV4(ReadOnlySpan<byte> b) =>
        b[0] == 0 // 0.0.0.0/8 this network
        || b[0] == 10 // 10.0.0.0/8 private
        || b[0] == 127 // 127.0.0.0/8 loopback
        || (b[0] == 100 && (b[1] & 0xC0) == 64) // 100.64.0.0/10 shared address space
        || (b[0] == 169 && b[1] == 254) // 169.254.0.0/16 link-local
        || (b[0] == 172 && (b[1] & 0xF0) == 16) // 172.16.0.0/12 private
        || (b[0] == 192 && b[1] == 0 && b[2] == 0) // 192.0.0.0/24 protocol assignments
        || (b[0] == 192 && b[1] == 168) // 192.168.0.0/16 private
        || (b[0] == 198 && (b[1] & 0xFE) == 18) // 198.18.0.0/15 benchmarking
        || b[0] >= 224; // 224.0.0.0/4 multicast and 240.0.0.0/4 reserved, including broadcast

    private static bool IsRestrictedV6(IPAddress address)
    {
        ReadOnlySpan<byte> b = address.GetAddressBytes();
        var allZeroHigh = true;
        for (var i = 0; i < 10; i++)
        {
            allZeroHigh &= b[i] == 0;
        }

        if (allZeroHigh)
        {
            // ::/128 unspecified, ::1/128 loopback, ::ffff:a.b.c.d IPv4-mapped; the deprecated ::a.b.c.d compatible form is refused as well.
            if (b[10] == 0xFF && b[11] == 0xFF)
            {
                return IsRestrictedV4(b.Slice(12, 4));
            }

            return true;
        }

        // 64:ff9b::/96 NAT64 carries an IPv4 address in its last four octets.
        if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xFF && b[3] == 0x9B && IsZero(b.Slice(4, 8)))
        {
            return IsRestrictedV4(b.Slice(12, 4));
        }

        return (b[0] & 0xFE) == 0xFC // fc00::/7 unique local
            || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80) // fe80::/10 link-local
            || (b[0] == 0xFE && (b[1] & 0xC0) == 0xC0) // fec0::/10 deprecated site-local
            || b[0] == 0xFF; // ff00::/8 multicast
    }

    private static bool IsZero(ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            if (value != 0)
            {
                return false;
            }
        }

        return true;
    }
}
