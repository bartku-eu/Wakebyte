using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
namespace Wakebyte.Services;

public static class NetworkCandidates
{
    public static IReadOnlyList<string> Hosts(Computer computer) => Distinct(computer.Host, computer.FallbackHost);
    public static IReadOnlyList<string> SshHosts(Computer computer) => computer.SshEnabled ? Distinct(computer.EffectiveSshHost, computer.FallbackHost) : [];
    private static IReadOnlyList<string> Distinct(params string?[] values)
    {
        var result = new List<string>();
        foreach (var value in values)
        {
            var host = value?.Trim() ?? "";
            if (host.Length > 0 && !result.Contains(host, StringComparer.OrdinalIgnoreCase)) result.Add(host);
        }
        return result;
    }
}

public static class WakeOnLan
{
    public static byte[] CreatePacket(string mac)
    {
        var bytes = PhysicalAddress.Parse(DeviceValidation.NormalizeMac(mac)).GetAddressBytes();
        if (bytes.Length != 6) throw new ArgumentException(L.T("adres_mac_musi_miec_szesc_bajtow"));
        var packet = new byte[102]; Array.Fill(packet, (byte)255, 0, 6);
        for (int index = 0; index < 16; index++) bytes.CopyTo(packet, 6 + index * 6);
        return packet;
    }
    public static async Task SendAsync(Computer computer, CancellationToken cancellationToken)
    {
        DeviceValidation.Validate(computer);
        using var client = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
        await client.SendAsync(CreatePacket(computer.Mac), new IPEndPoint(IPAddress.Parse(computer.Broadcast), computer.WolPort), cancellationToken);
    }
}

public static class RelayCommandResolver
{
    public static string Resolve(Computer target, string? template = null)
    {
        var text = string.IsNullOrWhiteSpace(template) ? DeviceValidation.DefaultRelayCommand : template!;
        DeviceValidation.ValidateRelayCommand(text);
        var mac = DeviceValidation.NormalizeMac(target.Mac ?? "");
        if (!System.Text.RegularExpressions.Regex.IsMatch(mac, @"^([0-9A-F]{2}:){5}[0-9A-F]{2}$")
            || mac == "00:00:00:00:00:00" || (Convert.ToByte(mac[..2], 16) & 1) != 0)
            throw new ArgumentException(L.T("podaj_indywidualny_adres_mac_np_aa_bb_cc_dd_ee_fe"));
        var broadcast = !string.IsNullOrWhiteSpace(target.Broadcast) && IPAddress.TryParse(target.Broadcast.Trim(), out var parsed)
            && parsed.AddressFamily == AddressFamily.InterNetwork ? parsed.ToString() : "255.255.255.255";
        var port = target.WolPort is > 0 and <= 65535 ? target.WolPort : 9;
        var ip = target.Host?.Trim() ?? "";
        return text.Replace("{mac}", mac, StringComparison.Ordinal)
                   .Replace("{ip}", ip, StringComparison.Ordinal)
                   .Replace("{broadcast}", broadcast, StringComparison.Ordinal)
                   .Replace("{port}", port.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }
}

public static class WakeRouteResolver
{
    public static WakeRoute Resolve(Computer target, IReadOnlyList<LocalSubnet>? localSubnets = null)
    {
        var subnets = localSubnets ?? LocalNetworks.GetLocalSubnets();
        IPAddress? broadcast = IPAddress.TryParse(target.Broadcast, out var parsedBroadcast) ? parsedBroadcast : null;
        IPAddress? host = IPAddress.TryParse(target.Host, out var parsedHost) ? parsedHost : null;
        var specificBroadcast = broadcast is not null && !broadcast.Equals(IPAddress.Broadcast);
        bool knownLocation = host is not null || specificBroadcast;
        bool local = host is not null
            ? subnets.Any(s => s.Contains(host))
            : specificBroadcast && subnets.Any(s => s.Broadcast.Equals(broadcast));
        if (target.RelayHostId is null) return !knownLocation || local ? WakeRoute.Direct : WakeRoute.Unavailable;
        return local ? WakeRoute.Direct : WakeRoute.Relay;
    }
}

public enum WakeRoute { Direct, Relay, Unavailable }

public sealed record ProbeResult(bool HostResponded, bool? SshResponded, string? HostAddress = null, string? SshAddress = null);

public sealed class NetworkProbe
{
    public async Task<ProbeResult> CheckAsync(Computer computer, CancellationToken cancellationToken)
    {
        var hostCandidates = NetworkCandidates.Hosts(computer);
        var sshCandidates = NetworkCandidates.SshHosts(computer);
        var pingTasks = hostCandidates.ToDictionary(x => x, x => PingAsync(x, cancellationToken), StringComparer.OrdinalIgnoreCase);
        var portHosts = computer.SshEnabled ? hostCandidates.Concat(sshCandidates).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() : [];
        var portTasks = portHosts.ToDictionary(x => x, x => PortAsync(x, computer.SshPort, cancellationToken), StringComparer.OrdinalIgnoreCase);
        await Task.WhenAll(pingTasks.Values.Cast<Task>().Concat(portTasks.Values));
        var hostResponses = hostCandidates.Select(host =>
        {
            var pingOk = pingTasks[host].Result;
            var portOk = portTasks.TryGetValue(host, out var port) && port.Result == true;
            var sshOnThisHost = sshCandidates.Contains(host, StringComparer.OrdinalIgnoreCase);
            return (Host: host, Responded: pingOk || (portOk && sshOnThisHost));
        }).ToList();
        var hostResponded = hostResponses.Any(x => x.Responded);
        string? hostAddress = hostResponses.FirstOrDefault(x => x.Responded).Host;
        bool? sshResponded = null;
        string? sshAddress = null;
        if (computer.SshEnabled)
        {
            var open = sshCandidates.Where(x => portTasks.TryGetValue(x, out var port) && port.Result == true).ToList();
            sshResponded = open.Count > 0;
            sshAddress = open.FirstOrDefault();
        }
        return new ProbeResult(hostResponded, sshResponded, hostAddress, sshAddress);
    }
    private static async Task<bool> PingAsync(string host, CancellationToken cancellationToken)
    {
        try { using var ping = new Ping(); return (await ping.SendPingAsync(host, TimeSpan.FromSeconds(2), cancellationToken: cancellationToken)).Status == IPStatus.Success; }
        catch (Exception e) when (e is PingException or SocketException or InvalidOperationException or ArgumentException) { return false; }
    }
    public static async Task<bool?> PortAsync(string host, int port, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try { using var tcp = new TcpClient(); await tcp.ConnectAsync(host, port, timeout.Token); return true; }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
        catch (SocketException) { return false; }
        catch (ArgumentException) { return false; }
    }
}
