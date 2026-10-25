using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
namespace Wakebyte.Services;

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
public sealed record ProbeResult(bool HostResponded, bool? SshResponded);
public sealed class NetworkProbe
{
    public async Task<ProbeResult> CheckAsync(Computer computer, CancellationToken cancellationToken)
    {
        var ping = PingAsync(computer.Host, cancellationToken);
        var ssh = computer.SshEnabled ? PortAsync(computer.EffectiveSshHost, computer.SshPort, cancellationToken) : Task.FromResult<bool?>(null);
        await Task.WhenAll(ping, ssh);
        return new(await ping || (await ssh == true && computer.EffectiveSshHost.Equals(computer.Host, StringComparison.OrdinalIgnoreCase)), await ssh);
    }
    private static async Task<bool> PingAsync(string host, CancellationToken cancellationToken)
    {
        try { using var ping = new Ping(); return (await ping.SendPingAsync(host, TimeSpan.FromSeconds(2), cancellationToken: cancellationToken)).Status == IPStatus.Success; }
        catch (Exception e) when (e is PingException or SocketException or InvalidOperationException) { return false; }
    }
    public static async Task<bool?> PortAsync(string host, int port, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try { using var tcp = new TcpClient(); await tcp.ConnectAsync(host, port, timeout.Token); return true; }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
        catch (SocketException) { return false; }
    }
}
