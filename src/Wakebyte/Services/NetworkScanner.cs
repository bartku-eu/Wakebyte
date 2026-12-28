using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace Wakebyte.Services;

public sealed record ScanProgress(int Completed, int Total);
public sealed record ScanHostResult(string Address, string Mac, string HostName, string Broadcast, string InterfaceName)
{
    public bool CanAdd => Mac.Length > 0;
}
public sealed record ScanSelection(IReadOnlyList<ScanHostResult> Hosts, string System);

public sealed class NetworkScanner
{
    private readonly Func<IPAddress, CancellationToken, Task<bool>> ping;
    private readonly Func<CancellationToken, Task<string>> readArp;
    private readonly Func<IPAddress, CancellationToken, Task<string>> reverseDns;
    public const int MaxConcurrency = 32;
    public NetworkScanner() : this(DefaultPingAsync, ReadWindowsArpAsync, DefaultReverseDnsAsync) { }
    internal NetworkScanner(Func<IPAddress, CancellationToken, Task<bool>> ping, Func<CancellationToken, Task<string>> readArp, Func<IPAddress, CancellationToken, Task<string>> reverseDns)
    {
        this.ping = ping; this.readArp = readArp; this.reverseDns = reverseDns;
    }
    public async Task<IReadOnlyList<ScanHostResult>> ScanAsync(LocalSubnet subnet, IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        subnet = LocalNetworks.LimitTo24(subnet);
        if (!LocalNetworks.IsPrivateIPv4(subnet.Address) || !LocalNetworks.IsPrivateIPv4(subnet.Broadcast))
            throw new ArgumentException(L.T("skanowanie_dozwolone_tylko_w_prywatnych_podsieciach"));
        var hosts = LocalNetworks.EnumerateHosts(subnet);
        var total = hosts.Count;
        var completed = 0;
        var progressGate = new object();
        var responded = new ConcurrentDictionary<IPAddress, bool>();
        await Parallel.ForEachAsync(hosts, new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrency, CancellationToken = ct }, async (address, token) =>
        {
            token.ThrowIfCancellationRequested();
            var ok = false;
            try { ok = await ping(address, token).WaitAsync(token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception e) when (e is PingException or SocketException or ArgumentException or InvalidOperationException or TimeoutException) { ok = false; }
            if (ok) responded[address] = true;
            lock (progressGate)
            {
                var done = ++completed;
                progress?.Report(new ScanProgress(done, total));
            }
        });
        ct.ThrowIfCancellationRequested();
        var arpText = await readArp(ct);
        ct.ThrowIfCancellationRequested();
        var arp = ParseArpTable(arpText);
        var found = new SortedDictionary<uint, IPAddress>();
        foreach (var address in hosts)
        {
            if (responded.ContainsKey(address) || arp.ContainsKey(address.ToString())) found[LocalNetworks.ToUInt32(address)] = address;
        }
        var names = new ConcurrentDictionary<IPAddress, string>();
        await Parallel.ForEachAsync(found.Values, new ParallelOptions { MaxDegreeOfParallelism = 16, CancellationToken = ct }, async (address, token) =>
        {
            token.ThrowIfCancellationRequested();
            var name = address.ToString();
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromMilliseconds(700));
                var resolved = (await reverseDns(address, timeout.Token).WaitAsync(timeout.Token))?.Trim();
                if (!string.IsNullOrWhiteSpace(resolved)) name = resolved;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception e) when (e is SocketException or ArgumentException or InvalidOperationException or TimeoutException or OperationCanceledException) { }
            names[address] = name;
        });
        ct.ThrowIfCancellationRequested();
        var results = new List<ScanHostResult>(found.Count);
        foreach (var address in found.Values)
        {
            var key = address.ToString();
            arp.TryGetValue(key, out var mac);
            results.Add(new ScanHostResult(key, mac ?? "", names.GetValueOrDefault(address, key), subnet.Broadcast.ToString(), subnet.InterfaceName));
        }
        return results;
    }
    public static IReadOnlyDictionary<string, string> ParseArpTable(string text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(text)) return result;
        var pattern = new Regex(@"(?<![\d.])(?<ip>(?:\d{1,3}\.){3}\d{1,3})\)?\s+(?:at\s+)?(?<mac>(?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2})(?![-:0-9A-Fa-f])", RegexOptions.CultureInvariant);
        foreach (Match match in pattern.Matches(text))
        {
            if (!IPAddress.TryParse(match.Groups["ip"].Value, out var address) || address.AddressFamily != AddressFamily.InterNetwork) continue;
            var bytes = address.GetAddressBytes();
            if (bytes.All(x => x == 0) || bytes.All(x => x == 255)) continue;
            if (!TryNormalizeMac(match.Groups["mac"].Value, out var mac)) continue;
            result[address.ToString()] = mac;
        }
        return result;
    }
    public static bool TryNormalizeMac(string? value, out string normalized)
    {
        normalized = DeviceValidation.NormalizeMac(value ?? "");
        if (!Regex.IsMatch(normalized, @"^([0-9A-F]{2}:){5}[0-9A-F]{2}$")) return false;
        if (normalized is "00:00:00:00:00:00" or "FF:FF:FF:FF:FF:FF") return false;
        if ((Convert.ToByte(normalized[..2], 16) & 1) != 0) return false;
        return true;
    }
    public static bool IsAlreadyAdded(IEnumerable<Computer> existing, string address, string mac)
    {
        var host = (address ?? "").Trim();
        var normalized = TryNormalizeMac(mac, out var value) ? value : "";
        return existing.Any(c =>
            (normalized.Length > 0 && string.Equals(c.Mac, normalized, StringComparison.OrdinalIgnoreCase))
            || (host.Length > 0 && c.Host.Equals(host, StringComparison.OrdinalIgnoreCase))
            || (host.Length > 0 && c.SshHost.Equals(host, StringComparison.OrdinalIgnoreCase))
            || (host.Length > 0 && c.FallbackHost.Length > 0 && c.FallbackHost.Equals(host, StringComparison.OrdinalIgnoreCase)));
    }
    private static async Task<bool> DefaultPingAsync(IPAddress address, CancellationToken ct)
    {
        using var pingClient = new Ping();
        try
        {
            var reply = await pingClient.SendPingAsync(address, TimeSpan.FromMilliseconds(500), cancellationToken: ct);
            return reply.Status == IPStatus.Success;
        }
        catch (PingException) { return false; }
        catch (SocketException) { return false; }
        catch (InvalidOperationException) { return false; }
    }
    private static async Task<string> DefaultReverseDnsAsync(IPAddress address, CancellationToken ct)
    {
        try
        {
            var entry = await Dns.GetHostEntryAsync(address).WaitAsync(ct);
            return string.IsNullOrWhiteSpace(entry.HostName) ? address.ToString() : entry.HostName;
        }
        catch (SocketException) { return address.ToString(); }
        catch (ArgumentException) { return address.ToString(); }
    }
    private static async Task<string> ReadWindowsArpAsync(CancellationToken ct)
    {
        if (!OperatingSystem.IsWindows()) return "";
        var executable = Path.Combine(Environment.SystemDirectory, "arp.exe");
        if (!File.Exists(executable)) throw new InvalidOperationException(L.T("nie_znaleziono_narzedzia_arp_w_systemie_windows"));
        var start = new ProcessStartInfo { FileName = executable, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        start.ArgumentList.Add("-a");
        using var process = Process.Start(start) ?? throw new InvalidOperationException(L.T("nie_udalo_sie_uruchomic_narzedzia_arp"));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var text = await stdout; _ = await stderr;
            if (process.ExitCode != 0) throw new InvalidOperationException(L.T("nie_udalo_sie_odczytac_tablicy_arp"));
            return text;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InvalidOperationException(L.T("nie_udalo_sie_odczytac_tablicy_arp")); }
        finally
        {
            if (!process.HasExited)
            {
                try { process.Kill(true); } catch (InvalidOperationException) { }
            }
        }
    }
}
