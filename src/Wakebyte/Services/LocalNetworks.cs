using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
namespace Wakebyte.Services;

public sealed record LocalSubnet(string InterfaceName, IPAddress Address, IPAddress Mask, IPAddress Network, IPAddress Broadcast, int PrefixLength, bool HasGateway)
{
    public string Cidr => $"{Network}/{PrefixLength}";
    public string Display => $"{InterfaceName} — {Cidr}";
    public override string ToString() => Display;
    public bool Contains(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var value = LocalNetworks.ToUInt32(address);
        var network = LocalNetworks.ToUInt32(Network);
        var broadcast = LocalNetworks.ToUInt32(Broadcast);
        return value >= network && value <= broadcast;
    }
}

public static class LocalNetworks
{
    public static IReadOnlyList<LocalSubnet> GetLocalSubnets()
    {
        var result = new List<LocalSubnet>();
        NetworkInterface[] interfaces;
        try { interfaces = NetworkInterface.GetAllNetworkInterfaces(); }
        catch (NetworkInformationException) { return result; }
        foreach (var nic in interfaces)
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            IPInterfaceProperties properties;
            try { properties = nic.GetIPProperties(); }
            catch (NetworkInformationException) { continue; }
            var hasGateway = properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
            foreach (var unicast in properties.UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                if (unicast.IPv4Mask is null || IPAddress.IsLoopback(unicast.Address)) continue;
                if (!IsPrivateIPv4(unicast.Address)) continue;
                var subnet = Build(nic.Name, unicast.Address, unicast.IPv4Mask, hasGateway);
                if (subnet is not null) result.Add(subnet);
            }
        }
        return result
            .OrderByDescending(x => x.HasGateway)
            .ThenBy(x => x.InterfaceName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => ToUInt32(x.Address))
            .ToList();
    }

    public static LocalSubnet? Build(string interfaceName, IPAddress address, IPAddress mask, bool hasGateway)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork || mask.AddressFamily != AddressFamily.InterNetwork) return null;
        if (!IsPrivateIPv4(address) || IPAddress.IsLoopback(address)) return null;
        var addressValue = ToUInt32(address);
        var maskValue = ToUInt32(mask);
        if (maskValue == 0) return null;
        var inverted = ~maskValue;
        if ((inverted & (inverted + 1)) != 0) return null;
        var network = addressValue & maskValue;
        var broadcast = network | ~maskValue;
        if (!IsPrivateIPv4(FromUInt32(network)) || !IsPrivateIPv4(FromUInt32(broadcast))) return null;
        var prefix = CountBits(maskValue);
        return new LocalSubnet(interfaceName, address, mask, FromUInt32(network), FromUInt32(broadcast), prefix, hasGateway);
    }

    public static LocalSubnet LimitTo24(LocalSubnet subnet)
    {
        if (subnet.PrefixLength >= 24) return subnet;
        var address = ToUInt32(subnet.Address);
        var network = address & 0xFFFFFF00u;
        return new LocalSubnet(subnet.InterfaceName, subnet.Address, FromUInt32(0xFFFFFF00u), FromUInt32(network), FromUInt32(network | 0xFFu), 24, subnet.HasGateway);
    }

    public static IReadOnlyList<LocalSubnet> GetScanSubnets()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<LocalSubnet>();
        foreach (var subnet in GetLocalSubnets())
        {
            var limited = LimitTo24(subnet);
            if (seen.Add($"{limited.InterfaceName}|{limited.Cidr}")) result.Add(limited);
        }
        return result;
    }

    public static IReadOnlyList<IPAddress> EnumerateHosts(LocalSubnet subnet)
    {
        var result = new List<IPAddress>();
        var network = ToUInt32(subnet.Network);
        var broadcast = ToUInt32(subnet.Broadcast);
        if (broadcast <= network) return result;
        for (var value = network + 1; value < broadcast && result.Count < 254; value++) result.Add(FromUInt32(value));
        return result;
    }

    public static bool IsPrivateIPv4(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10
            || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
            || (bytes[0] == 192 && bytes[1] == 168)
            || (bytes[0] == 169 && bytes[1] == 254);
    }

    public static uint ToUInt32(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    public static IPAddress FromUInt32(uint value) => new([(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value]);

    private static int CountBits(uint value)
    {
        var count = 0;
        while (value != 0) { count += (int)(value & 1); value >>= 1; }
        return count;
    }
}
