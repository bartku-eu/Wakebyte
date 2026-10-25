using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Renci.SshNet.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;
using Renci.SshNet.Common;
namespace Wakebyte.Services;

public enum RemoteAction { Test, PowerOff, Reboot }
public sealed record LoginCredentials(string User, string Secret, bool RememberUser, bool RememberSecret, string SudoPassword = "");
public sealed record SshResult(bool Confirmed, bool Disconnected, string Message);
public static class RemoteCommands
{
    public static string Build(Computer computer, RemoteAction action)
    {
        if (action == RemoteAction.Test) return "whoami";
        if (computer.UseCustomCommands) return (action == RemoteAction.Reboot ? computer.RebootCommand : computer.PowerOffCommand).Trim();
        if (computer.System == "Windows") return action == RemoteAction.Reboot ? "shutdown.exe /r /t 0" : "shutdown.exe /s /t 0";
        var command = action == RemoteAction.Reboot ? "/usr/bin/systemctl --no-block reboot" : "/usr/bin/systemctl --no-block poweroff";
        return computer.Elevation switch { "direct" => command, "sudo-password" => "sudo -S -p '' -- " + command, _ => "sudo -n -- " + command };
    }
}
public static class CommandRequirements
{
    public static bool NeedsSudoPassword(Computer c, RemoteAction action) => action != RemoteAction.Test && c.System != "Windows" && (c.UseCustomCommands ? c.CustomSudoPassword : c.Elevation == "sudo-password");
    public static string Failure(int? code) => code switch
    {
        127 => L.T("kod_127_zdalny_system_nie_znalazl_polecenia_sprawdz_wybrany_syst"),
        126 => L.T("kod_126_polecenie_istnieje_ale_nie_mozna_go_wykonac_sprawdz_upra"),
        null => L.T("serwer_nie_potwierdzil_wyniku_polecenia"),
        _ => L.F("polecenie_zakonczylo_sie_kodem_sprawdz_uprawnienia_konta_tryb_su", code)
    };
}
internal sealed class ModernKeySource(PrivateKeyFile key) : IPrivateKeySource
{
    // Prefer RSA SHA-2 and do not send deprecated RSA/SHA-1 authentication requests.
    public IReadOnlyCollection<HostAlgorithm> HostKeyAlgorithms { get; } = key.HostKeyAlgorithms.Where(x => x.Name != "ssh-rsa").ToArray();
}
public sealed class SshService(KnownHosts knownHosts)
{
    public Task<SshResult> ExecuteAsync(Computer computer, LoginCredentials credentials, RemoteAction action, CancellationToken ct) => Task.Run(async () =>
    {
        DeviceValidation.Validate(computer);
        if (!computer.SshEnabled) throw new InvalidOperationException(L.T("ssh_nie_jest_skonfigurowane_dla_tego_urzadzenia"));
        if (string.IsNullOrWhiteSpace(credentials.User)) throw new ArgumentException(L.T("podaj_uzytkownika_ssh"));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(computer.TimeoutSeconds + 20));
        PrivateKeyFile? key = null;
        try
        {
            AuthenticationMethod[] methods;
            if (computer.Auth == "Klucz SSH") { key = string.IsNullOrEmpty(credentials.Secret) ? new PrivateKeyFile(computer.KeyPath) : new PrivateKeyFile(computer.KeyPath, credentials.Secret); methods = [new PrivateKeyAuthenticationMethod(credentials.User, new ModernKeySource(key))]; }
            else
            {
                var password = new PasswordAuthenticationMethod(credentials.User, credentials.Secret);
                var interactive = new KeyboardInteractiveAuthenticationMethod(credentials.User);
                interactive.AuthenticationPrompt += (_, args) => { foreach (var prompt in args.Prompts) if (!prompt.IsEchoed && (prompt.Request.Contains("password", StringComparison.OrdinalIgnoreCase) || prompt.Request.Contains("hasło", StringComparison.OrdinalIgnoreCase))) prompt.Response = credentials.Secret; };
                methods = [password, interactive];
                // Password authentication is explicit: unknown interactive/MFA prompts are never auto-filled.
            }
            var connection = new ConnectionInfo(computer.EffectiveSshHost, computer.SshPort, credentials.User, methods) { Timeout = TimeSpan.FromSeconds(computer.TimeoutSeconds) };
            using var client = new SshClient(connection) { KeepAliveInterval = TimeSpan.FromSeconds(5) };
            HostKeyApprovalRequiredException? approval = null;
            client.HostKeyReceived += (_, args) =>
            {
                var presented = new HostIdentity(KnownHosts.Endpoint(computer), args.HostKeyName, "SHA256:" + Convert.ToBase64String(SHA256.HashData(args.HostKey)).TrimEnd('='));
                args.CanTrust = knownHosts.Matches(presented);
                if (!args.CanTrust) approval = new(presented, knownHosts.Get(presented.Endpoint));
            };
            try { await client.ConnectAsync(deadline.Token).ConfigureAwait(false); }
            catch when (approval is not null) { throw approval; }
            using var command = client.CreateCommand(RemoteCommands.Build(computer, action));
            command.CommandTimeout = TimeSpan.FromSeconds(15);
            try
            {
                var execution = command.ExecuteAsync(deadline.Token);
                if (CommandRequirements.NeedsSudoPassword(computer, action))
                {
                    using var input = command.CreateInputStream();
                    var bytes = Encoding.UTF8.GetBytes(credentials.SudoPassword + "\n");
                    try { await input.WriteAsync(bytes, deadline.Token); await input.FlushAsync(deadline.Token); } finally { CryptographicOperations.ZeroMemory(bytes); }
                }
                await execution.ConfigureAwait(false);
                if (command.ExitStatus is not 0)
                    throw new RemoteCommandException(CommandRequirements.Failure(command.ExitStatus));
                return new SshResult(true, false, action == RemoteAction.Test ? L.T("logowanie_ssh_i_polecenie_testowe_zakonczone_poprawnie") : L.T("serwer_potwierdzil_przyjecie_polecenia"));
            }
            catch (Exception e) when (action != RemoteAction.Test && e is SshConnectionException or SocketException or IOException)
            {
                return new SshResult(false, true, L.T("polaczenie_zostalo_przerwane_podczas_polecenia_wynik_niepotwierd"));
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException(L.T("przekroczono_czas_operacji_ssh")); }
        finally { key?.Dispose(); }
    }, ct);
}
public sealed class RemoteCommandException(string message) : Exception(message);
public static class ErrorMessages
{
    public static string For(Exception error) => error switch
    {
        HostKeyApprovalRequiredException => L.T("nie_zatwierdzono_klucza_serwera_ssh"),
        SshAuthenticationException => L.T("logowanie_ssh_odrzucone_sprawdz_uzytkownika_haslo_lub_klucz_oraz"),
        SshPassPhraseNullOrEmptyException => L.T("klucz_prywatny_wymaga_hasla_wprowadz_je_w_oknie_logowania"),
        SshOperationTimeoutException or TimeoutException => L.T("przekroczono_czas_oczekiwania_na_odpowiedz_ssh"),
        SshConnectionException => L.T("nie_udalo_sie_nawiazac_bezpiecznego_polaczenia_ssh_sprawdz_host"),
        SocketException => L.T("brak_polaczenia_z_hostem_sprawdz_adres_port_siec_i_zapore"),
        OperationCanceledException => L.T("operacje_anulowano_wyslanego_polecenia_wylaczenia_lub_restartu_n"),
        FileNotFoundException => L.T("nie_znaleziono_pliku_klucza_ssh"),
        UnauthorizedAccessException => L.T("brak_dostepu_do_pliku_lub_katalogu_danych"),
        RemoteCommandException or ArgumentException => error.Message,
        _ => L.T("operacja_nie_powiodla_sie_sprawdz_ustawienia_i_dostep_do_danych")
    };
}
