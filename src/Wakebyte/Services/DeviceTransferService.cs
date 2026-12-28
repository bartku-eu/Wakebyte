using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
namespace Wakebyte.Services;

public sealed class TransferDocument
{
    [JsonPropertyName("format")] public string Format { get; set; } = "";
    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("exportedAt")] public DateTimeOffset ExportedAt { get; set; }
    [JsonPropertyName("devices")] public List<Computer> Devices { get; set; } = [];
}

public sealed record ImportResult(IReadOnlyList<Computer> Devices, int Added, int Updated, int SkippedDuplicates, int ClearedRelayReferences, IReadOnlyList<string> Notes);

public sealed class DeviceTransferService
{
    public const string FormatName = "wakebyte.devices";
    public const int FormatVersion = 1;
    public const long MaxFileBytes = 10 * 1024 * 1024;
    public const int MaxDevices = 2000;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    public async Task ExportAsync(string path, IEnumerable<Computer> devices, CancellationToken ct)
    {
        var snapshot = devices.Select(Clone).ToList();
        DeviceValidation.ValidateList(snapshot);
        foreach (var device in snapshot) device.RememberSecret = false;
        var document = new TransferDocument { Format = FormatName, Version = FormatVersion, ExportedAt = DateTimeOffset.UtcNow, Devices = snapshot };
        var payload = JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
            {
                await stream.WriteAsync(payload, ct);
                await stream.FlushAsync(ct);
                stream.Flush(true);
            }
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public async Task<TransferDocument> ReadDocumentAsync(string path, CancellationToken ct)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException(L.T("nie_znaleziono_pliku_importu"), path);
        if (info.Length > MaxFileBytes) throw new InvalidDataException(L.T("plik_importu_jest_zbyt_duzy"));
        var bytes = await File.ReadAllBytesAsync(path, ct);
        TransferDocument? document;
        try { document = JsonSerializer.Deserialize<TransferDocument>(bytes, JsonOptions); }
        catch (JsonException) { throw new InvalidDataException(L.T("niepoprawny_format_pliku_konfiguracji")); }
        if (document is null || !string.Equals(document.Format, FormatName, StringComparison.Ordinal)) throw new InvalidDataException(L.T("niepoprawny_format_pliku_konfiguracji"));
        if (document.Version != FormatVersion) throw new InvalidDataException(L.F("nieobslugiwana_wersja_pliku_konfiguracji", document.Version));
        if (document.Devices is null) throw new InvalidDataException(L.T("niepoprawny_format_pliku_konfiguracji"));
        if (document.Devices.Count > MaxDevices) throw new InvalidDataException(L.T("plik_importu_zawiera_zbyt_wiele_urzadzen"));
        var ids = new HashSet<Guid>();
        foreach (var device in document.Devices)
        {
            if (device is null) throw new InvalidDataException(L.T("niepoprawny_format_pliku_konfiguracji"));
            try { DeviceValidation.Validate(device); }
            catch (ArgumentException e) { throw new InvalidDataException(e.Message, e); }
            if (!ids.Add(device.Id)) throw new InvalidDataException(L.T("powtorzony_identyfikator_urzadzenia"));
            device.RememberSecret = false;
        }
        return document;
    }
    public ImportResult Merge(IEnumerable<Computer> current, TransferDocument imported)
    {
        var existing = current.ToList();
        DeviceValidation.ValidateList(existing);
        var merged = existing.Select(Clone).ToList();
        var added = 0; var updated = 0; var skipped = 0; var cleared = 0;
        var notes = new List<string>();
        foreach (var incoming in imported.Devices)
        {
            var copy = Clone(incoming);
            var index = merged.FindIndex(x => x.Id == copy.Id);
            if (index >= 0)
            {
                copy.RememberSecret = merged[index].RememberSecret;
                merged[index] = copy;
                updated++;
                continue;
            }
            if (merged.Any(x => IsDuplicate(x, copy)))
            {
                skipped++;
                notes.Add(L.F("import_pominieto_duplikat", copy.Name));
                continue;
            }
            copy.RememberSecret = false;
            merged.Add(copy);
            added++;
        }
        foreach (var device in merged)
        {
            if (device.RelayHostId is not { } relayId) continue;
            var relay = merged.FirstOrDefault(x => x.Id == relayId);
            if (relay is null || !relay.SshEnabled || relay.Id == device.Id)
            {
                device.RelayHostId = null;
                cleared++;
                notes.Add(L.F("import_usunieto_nieistniejace_powiazanie_posrednika", device.Name));
            }
        }
        try { DeviceValidation.ValidateList(merged); }
        catch (ArgumentException e) { throw new InvalidDataException(e.Message, e); }
        return new ImportResult(merged, added, updated, skipped, cleared, notes);
    }
    public Task<TransferDocument> ImportAsync(string path, CancellationToken ct) => ReadDocumentAsync(path, ct);
    private static bool IsDuplicate(Computer existing, Computer incoming)
    {
        var existingMac = string.IsNullOrWhiteSpace(existing.Mac) ? "" : DeviceValidation.NormalizeMac(existing.Mac);
        var incomingMac = string.IsNullOrWhiteSpace(incoming.Mac) ? "" : DeviceValidation.NormalizeMac(incoming.Mac);
        var sameMac = existingMac.Length > 0 && existingMac == incomingMac;
        var existingHosts = new[] { existing.Host, existing.SshHost, existing.FallbackHost }.Where(x => x.Length > 0);
        var incomingHosts = new[] { incoming.Host, incoming.SshHost, incoming.FallbackHost }.Where(x => x.Length > 0);
        var sameHost = existingHosts.Any(x => incomingHosts.Contains(x, StringComparer.OrdinalIgnoreCase));
        return sameMac || sameHost;
    }
    private static Computer Clone(Computer computer)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(computer, JsonOptions);
        return JsonSerializer.Deserialize<Computer>(bytes, JsonOptions) ?? throw new InvalidDataException(L.T("niepoprawny_format_pliku_konfiguracji"));
    }
}
