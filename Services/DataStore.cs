using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json.Serialization;
namespace Wakebyte.Services;

public sealed class DataStore
{
    public string DirectoryPath { get; }
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly HashSet<string> recoveredFiles = [];
    public List<string> RecoveryMessages { get; } = [];
    public static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Wakebyte");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public DataStore(string? directory = null)
    {
        DirectoryPath = directory ?? DefaultDirectory;
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(DirectoryPath);
        else Directory.CreateDirectory(DirectoryPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
    public async Task<T> ReadAsync<T>(string name, Func<T> empty, Action<T>? validate = null)
    {
        await gate.WaitAsync();
        try
        {
            var path = Path.Combine(DirectoryPath, name);
            if (!File.Exists(path) && !File.Exists(path + ".bak")) return empty();
            Exception? first = null;
            foreach (var candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try { var result = JsonSerializer.Deserialize<T>(await File.ReadAllTextAsync(candidate), Options) ?? throw new InvalidDataException(L.T("pusty_plik_danych")); validate?.Invoke(result); if (candidate != path) { recoveredFiles.Add(name); RecoveryMessages.Add(L.F("odtworzono_z_kopii_zapasowej", name)); } return result; }
                catch (Exception e) when (e is JsonException or IOException or InvalidDataException or ArgumentException or NullReferenceException) { first ??= e; }
            }
            throw new InvalidDataException(L.F("nie_mozna_odczytac_ani_jego_kopii_zapasowej_pliki_pozostawiono_b", name), first);
        }
        finally { gate.Release(); }
    }
    public async Task WriteAsync<T>(string name, T value)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(value, Options);
        await gate.WaitAsync();
        var path = Path.Combine(DirectoryPath, name);
        var temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { await stream.WriteAsync(payload); stream.Flush(true); }
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            if (File.Exists(path)) { if (recoveredFiles.Contains(name)) File.Copy(path, path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"), true); else File.Copy(path, path + ".bak", true); }
            File.Move(temporary, path, true); recoveredFiles.Remove(name);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); gate.Release(); }
    }
}
public sealed record LogEntry(DateTimeOffset Time, string Device, string Action, string Result)
{
    public LogTranslation? ActionTranslation { get; set; }
    public LogTranslation? ResultTranslation { get; set; }
    [JsonIgnore] public string DisplayAction => ActionTranslation?.Render(Action) ?? Action;
    [JsonIgnore] public string DisplayResult => ResultTranslation?.Render(Result) ?? Result;
    internal void CaptureTranslations()
    {
        ActionTranslation ??= Localizer.Current.CaptureLog(Action);
        ResultTranslation ??= Localizer.Current.CaptureLog(Result);
    }
}
public sealed class ActivityLog
{
    private readonly DataStore store;
    private readonly SemaphoreSlim gate = new(1, 1);
    public List<LogEntry> Entries { get; private set; } = [];
    public ActivityLog(DataStore store) => this.store = store;
    public async Task LoadAsync()
    {
        Entries = await store.ReadAsync("activity.json", () => new List<LogEntry>(), rows => { if (rows.Exists(x => x is null || x.Device is null || x.Action is null || x.Result is null || !Valid(x.ActionTranslation) || !Valid(x.ResultTranslation))) throw new InvalidDataException(L.T("niepoprawny_dziennik_dzialan")); });
        foreach (var entry in Entries) entry.CaptureTranslations();
    }
    private static bool Valid(LogTranslation? text) => text is null || !string.IsNullOrWhiteSpace(text.Key) && text.Arguments is { Length: <= 16 } && Array.TrueForAll(text.Arguments, x => x is not null);
    public async Task AppendAsync(string device, string action, string result)
    {
        await gate.WaitAsync();
        try { var entry = new LogEntry(DateTimeOffset.Now, device, action, result); entry.CaptureTranslations(); Entries.Insert(0, entry); if (Entries.Count > 500) Entries.RemoveRange(500, Entries.Count - 500); await store.WriteAsync("activity.json", Entries); }
        finally { gate.Release(); }
    }
}
