using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
namespace Wakebyte.Services;

public sealed record SavedSecret(string User, string Secret, string Context);
public sealed class CredentialVault
{
    public bool Available => OperatingSystem.IsWindows() || (OperatingSystem.IsLinux() && File.Exists("/usr/bin/secret-tool"));
    public static string Context(Computer c) => $"{c.EffectiveSshHost.ToLowerInvariant()}:{c.SshPort}|{c.Auth}|{c.KeyPath}";
    private static string Target(Guid id) => "Wakebyte/device/" + id.ToString("N");
    public async Task<SavedSecret?> ReadAsync(Computer computer, CancellationToken ct)
    {
        if (!Available || !computer.RememberSecret) return null;
        var payload = OperatingSystem.IsWindows() ? await Task.Run(() => WindowsRead(Target(computer.Id)), ct) : await SecretToolAsync("lookup", computer.Id, null, ct);
        if (payload is null) return null;
        try { var result = JsonSerializer.Deserialize<SavedSecret>(payload); return result?.Context == Context(computer) && (computer.User.Length == 0 || computer.User == result.User) ? result : null; }
        catch (JsonException) { return null; }
    }
    public async Task StoreAsync(Computer computer, string user, string secret, CancellationToken ct)
    {
        if (!Available) throw new InvalidOperationException(L.T("brak_bezpiecznego_magazynu_poswiadczen_na_linux_zainstaluj_secre"));
        var payload = JsonSerializer.Serialize(new SavedSecret(user, secret, Context(computer)));
        if (OperatingSystem.IsWindows()) await Task.Run(() => WindowsWrite(Target(computer.Id), user, payload), ct);
        else await SecretToolAsync("store", computer.Id, payload, ct);
    }
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        if (!Available) return;
        if (OperatingSystem.IsWindows()) await Task.Run(() => { if (!CredDelete(Target(id), 1, 0) && Marshal.GetLastWin32Error() != 1168) throw new Win32Exception(Marshal.GetLastWin32Error(), L.T("nie_udalo_sie_usunac_poswiadczen")); }, ct);
        else await SecretToolAsync("clear", id, null, ct);
    }
    private static string? WindowsRead(string target)
    {
        if (!CredRead(target, 1, 0, out var pointer)) { var error = Marshal.GetLastWin32Error(); if (error == 1168) return null; throw new Win32Exception(error, L.T("nie_udalo_sie_odczytac_magazynu_poswiadczen")); }
        try { var credential = Marshal.PtrToStructure<NativeCredential>(pointer); var bytes = new byte[credential.BlobSize]; Marshal.Copy(credential.Blob, bytes, 0, bytes.Length); try { return Encoding.UTF8.GetString(bytes); } finally { CryptographicOperations.ZeroMemory(bytes); } }
        finally { CredFree(pointer); }
    }
    private static void WindowsWrite(string target, string user, string payload)
    {
        var bytes = Encoding.UTF8.GetBytes(payload);
        if (bytes.Length > 2560) throw new InvalidOperationException(L.T("dane_sa_zbyt_dlugie_dla_magazynu_poswiadczen_windows"));
        var pointer = Marshal.AllocHGlobal(bytes.Length);
        try { Marshal.Copy(bytes, 0, pointer, bytes.Length); var value = new NativeCredential { Type = 1, TargetName = target, UserName = user, BlobSize = (uint)bytes.Length, Blob = pointer, Persist = 2 }; if (!CredWrite(ref value, 0)) throw new Win32Exception(Marshal.GetLastWin32Error(), L.T("nie_udalo_sie_zapisac_poswiadczen")); }
        finally { CryptographicOperations.ZeroMemory(bytes); Marshal.Copy(bytes, 0, pointer, bytes.Length); Marshal.FreeHGlobal(pointer); }
    }
    private static async Task<string?> SecretToolAsync(string verb, Guid id, string? payload, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var start = new ProcessStartInfo("/usr/bin/secret-tool") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        start.ArgumentList.Add(verb); if (verb == "store") start.ArgumentList.Add("--label=Wakebyte SSH");
        foreach (var argument in new[] { "application", "wakebyte", "device", id.ToString("N") }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException(L.T("nie_mozna_uruchomic_magazynu_poswiadczen"));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token); var error = process.StandardError.ReadToEndAsync(timeout.Token);
            if (payload is not null) await process.StandardInput.WriteAsync(payload.AsMemory(), timeout.Token);
            process.StandardInput.Close();
            await process.WaitForExitAsync(timeout.Token); var text = await output; var errorText = await error;
            if (process.ExitCode == 1 && (verb is "lookup" or "clear") && string.IsNullOrWhiteSpace(errorText)) return null;
            if (process.ExitCode != 0) throw new IOException(L.T("magazyn_secret_service_jest_niedostepny_lub_zablokowany_mozesz_k"));
            return text.TrimEnd('\r', '\n');
        }
        finally { if (!process.HasExited) process.Kill(true); }
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeCredential
    {
        public uint Flags, Type;
        public string? TargetName, Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint BlobSize;
        public IntPtr Blob;
        public uint Persist, AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias, UserName;
    }
    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);
    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool CredWrite(ref NativeCredential credential, uint flags);
    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool CredDelete(string target, uint type, uint flags);
    [DllImport("advapi32.dll")] private static extern void CredFree(IntPtr pointer);
}
