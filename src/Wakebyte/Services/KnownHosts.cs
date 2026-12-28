using System;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace Wakebyte.Services;

public sealed record HostIdentity(string Endpoint, string Algorithm, string Fingerprint);
public sealed class HostKeyApprovalRequiredException(HostIdentity presented, HostIdentity? previous) : Exception(L.T("klucz_serwera_ssh_wymaga_zatwierdzenia"))
{
    public HostIdentity Presented { get; } = presented;
    public HostIdentity? Previous { get; } = previous;
}
public sealed class KnownHosts
{
    private readonly DataStore store;
    private Dictionary<string, HostIdentity> hosts = new(StringComparer.OrdinalIgnoreCase);
    public KnownHosts(DataStore store) => this.store = store;
    public async Task LoadAsync() => hosts = await store.ReadAsync("known-hosts.json", () => new Dictionary<string, HostIdentity>());
    public static string Endpoint(Computer c) => Endpoint(c, c.EffectiveSshHost);
    public static string Endpoint(Computer c, string host) => $"[{host.Trim().ToLowerInvariant()}]:{c.SshPort}";
    public HostIdentity? Get(string endpoint) { lock (hosts) return hosts.GetValueOrDefault(endpoint); }
    public bool Matches(HostIdentity host) => Get(host.Endpoint) is { } known && known.Algorithm == host.Algorithm && known.Fingerprint == host.Fingerprint;
    public async Task TrustAsync(HostIdentity host)
    {
        Dictionary<string, HostIdentity> next; lock (hosts) { next = new(hosts); next[host.Endpoint] = host; }
        await store.WriteAsync("known-hosts.json", next); lock (hosts) hosts[host.Endpoint] = host;
    }
}
