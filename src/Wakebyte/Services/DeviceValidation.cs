using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
namespace Wakebyte.Services;

public static class DeviceValidation
{
    public const string DefaultRelayCommand = "wakeonlan -i {broadcast} -p {port} {mac}";
    private static readonly string[] RelayPlaceholders = ["{mac}", "{ip}", "{broadcast}", "{port}"];
    public static string NormalizeMac(string value) => value.Trim().Replace('-', ':').ToUpperInvariant();
    public static void Validate(Computer c)
    {
        if (c.Id == Guid.Empty || string.IsNullOrWhiteSpace(c.Name) || c.Name.Length > 120) throw new ArgumentException(L.T("podaj_nazwe_komputera_maksymalnie_120_znakow"));
        if (!IsHost(c.Host) || (c.SshHost.Length > 0 && !IsHost(c.SshHost))) throw new ArgumentException(L.T("podaj_poprawny_adres_ip_lub_nazwe_hosta_bez_portu_i_prefiksu_ssh"));
        if (c.FallbackHost.Length > 0 && !IsHost(c.FallbackHost)) throw new ArgumentException(L.T("podaj_poprawny_adres_ip_lub_nazwe_hosta_bez_portu_i_prefiksu_ssh"));
        if (c.FallbackHost.Length > 0 && c.FallbackHost.Equals(c.Host, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException(L.T("adres_zapasowy_musi_byc_inny_niz_adres_glowny"));
        if (!Regex.IsMatch(c.Mac, @"^([0-9A-F]{2}:){5}[0-9A-F]{2}$") || c.Mac == "00:00:00:00:00:00" || (Convert.ToByte(c.Mac[..2], 16) & 1) != 0) throw new ArgumentException(L.T("podaj_indywidualny_adres_mac_np_aa_bb_cc_dd_ee_fe"));
        if (c.SshPort is < 1 or > 65535 || c.WolPort is < 1 or > 65535) throw new ArgumentException(L.T("porty_musza_miescic_sie_w_zakresie_165535"));
        if (!IPAddress.TryParse(c.Broadcast, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.GetAddressBytes()[0] is >= 224 and <= 239) throw new ArgumentException(L.T("podaj_adres_rozgloszeniowy_ipv4_np_192_168_1_255"));
        if (c.TimeoutSeconds is < 3 or > 60) throw new ArgumentException(L.T("limit_czasu_polaczenia_musi_wynosic_360_sekund"));
        if (!new[] { "Windows", "Fedora", "Debian", "Inny Linux" }.Contains(c.System) || !new[] { "Hasło", "Klucz SSH" }.Contains(c.Auth)) throw new ArgumentException(L.T("nieobslugiwany_profil_systemu_lub_logowania"));
        if (c.SshEnabled && c.Auth == "Klucz SSH" && string.IsNullOrWhiteSpace(c.KeyPath)) throw new ArgumentException(L.T("wskaz_plik_klucza_prywatnego_ssh"));
        foreach (var command in new[] { c.PowerOffCommand, c.RebootCommand })
        {
            if (string.IsNullOrEmpty(command)) continue;
            if (command.Length > 1024 || command.Any(char.IsControl)) throw new ArgumentException(L.T("polecenia_ssh_musza_byc_w_jednej_linii_do_1024_znakow"));
        }
        if (c.User.Contains('\n') || c.User.Contains('\r')) throw new ArgumentException(L.T("niepoprawna_nazwa_uzytkownika"));
        if (c.RelayHostId is { } relayId)
        {
            if (relayId == c.Id) throw new ArgumentException(L.T("serwer_posredni_nie_moze_byc_tym_samym_urzadzeniem"));
            ValidateRelayCommand(c.RelayCommand);
        }
    }
    public static void ValidateRelayCommand(string? template)
    {
        if (string.IsNullOrWhiteSpace(template) || template.Length > 1024 || template.Any(char.IsControl)) throw new ArgumentException(L.T("wpisz_szablon_polecenia_posrednika_w_jednej_linii_do_1024_znak"));
        var remaining = template;
        foreach (var placeholder in RelayPlaceholders) remaining = remaining.Replace(placeholder, "");
        if (remaining.Contains('{') || remaining.Contains('}')) throw new ArgumentException(L.T("szablon_polecenia_posrednika_zawiera_nieznany_placeholder"));
        if (!template.Contains("{mac}", StringComparison.Ordinal)) throw new ArgumentException(L.T("szablon_polecenia_posrednika_wymaga_placeholder_mac"));
    }
    public static bool IsHost(string host) => host.Length is > 0 and <= 253 && host == host.Trim() && !host.Any(char.IsWhiteSpace) && Uri.CheckHostName(host) != UriHostNameType.Unknown;
    public static void ValidateList(IEnumerable<Computer> items)
    {
        var list = items.ToList();
        var ids = new HashSet<Guid>();
        var byId = new Dictionary<Guid, Computer>();
        foreach (var c in list)
        {
            Validate(c);
            if (!ids.Add(c.Id)) throw new InvalidDataException(L.T("powtorzony_identyfikator_urzadzenia"));
            byId[c.Id] = c;
        }
        foreach (var c in list)
        {
            if (c.RelayHostId is not { } relayId) continue;
            if (!byId.TryGetValue(relayId, out var relay)) throw new ArgumentException(L.T("wskazany_serwer_posredni_nie_istnieje"));
            if (!relay.SshEnabled) throw new ArgumentException(L.T("serwer_posredni_musi_miec_wlaczone_ssh"));
        }
        foreach (var c in list)
        {
            var seen = new HashSet<Guid>();
            for (var current = c; current.RelayHostId is { } nextId; current = byId[nextId])
            {
                if (!seen.Add(current.Id)) throw new ArgumentException(L.T("petla_serwerow_posrednich"));
                if (!byId.TryGetValue(nextId, out var next)) break;
                if (seen.Contains(next.Id)) throw new ArgumentException(L.T("petla_serwerow_posrednich"));
            }
        }
    }
}
