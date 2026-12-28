using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Wakebyte.Services;
namespace Wakebyte;

internal sealed class SshWorkflow(CredentialVault vault, KnownHosts hosts, SshService ssh)
{
    private static async Task<LoginCredentials?> AskLoginAsync(Window owner, Computer c, SavedSecret? saved, bool available, bool remember, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var dialog = new SshLogin(c, saved, available, remember);
        using var registration = ct.Register(() => Dispatcher.UIThread.Post(() => dialog.Close()));
        var result = await dialog.ShowDialog<LoginCredentials?>(owner); ct.ThrowIfCancellationRequested(); return result;
    }
    public Task<(SshResult Result, LoginCredentials Credentials)?> RunAsync(Window owner, Computer computer, RemoteAction action, bool allowRemember, CancellationToken ct) =>
        RunWithLoginAsync(owner, computer, allowRemember, credentials => ssh.ExecuteAsync(computer, credentials, action, ct), ct);
    public Task<(SshResult Result, LoginCredentials Credentials)?> RunRelayAsync(Window owner, Computer relayHost, string command, bool allowRemember, CancellationToken ct) =>
        RunWithLoginAsync(owner, relayHost, allowRemember, credentials => ssh.ExecuteRelayCommandAsync(relayHost, credentials, command, ct), ct);
    private async Task<(SshResult Result, LoginCredentials Credentials)?> RunWithLoginAsync(Window owner, Computer loginDevice, bool allowRemember, Func<LoginCredentials, Task<SshResult>> execute, CancellationToken ct)
    {
        SavedSecret? saved = null;
        try { saved = await vault.ReadAsync(loginDevice, ct); }
        catch (Exception e) when (e is not OperationCanceledException) { await Dialogs.Info(owner, L.T("magazyn_poswiadczen"), L.T("nie_udalo_sie_odczytac_zapamietanych_danych_podaj_je_recznie")); }
        LoginCredentials? credentials = saved is not null ? new(saved.User, saved.Secret, loginDevice.RememberUser, loginDevice.RememberSecret) : await AskLoginAsync(owner, loginDevice, saved, vault.Available, allowRemember, ct);
        if (credentials is null) return null;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try { return (await execute(credentials), credentials); }
            catch (HostKeyApprovalRequiredException approval)
            {
                var previous = approval.Previous;
                var message = previous is null ? L.T("pierwsze_polaczenie_z_tym_serwerem_porownaj_odcisk_z_odciskiem_n") : L.T("uwaga_klucz_serwera_ulegl_zmianie_moze_to_oznaczac_reinstalacje");
                message += L.F("host_typ_nowy_odcisk", approval.Presented.Endpoint, approval.Presented.Algorithm, approval.Presented.Fingerprint);
                if (previous is not null) message += L.F("poprzedni_odcisk", previous.Fingerprint);
                if (!await Dialogs.Confirm(owner, previous is null ? L.T("zaufanie_do_serwera_ssh") : L.T("zmieniony_klucz_serwera"), message, L.T("ufam_temu_kluczowi"), ct)) return null;
                await hosts.TrustAsync(approval.Presented);
            }
            catch (Renci.SshNet.Common.SshAuthenticationException) when (saved is not null)
            {
                await vault.DeleteAsync(loginDevice.Id, ct); loginDevice.RememberSecret = false; saved = null;
                await Dialogs.Info(owner, L.T("logowanie_ssh"), L.T("zapisane_dane_zostaly_odrzucone_i_usuniete_z_magazynu_wprowadz_p"));
                credentials = await AskLoginAsync(owner, loginDevice, null, vault.Available, allowRemember, ct);
                if (credentials is null) return null;
            }
        }
        throw new InvalidOperationException(L.T("nie_udalo_sie_potwierdzic_stabilnej_tozsamosci_serwera_lub_popra"));
    }
}
