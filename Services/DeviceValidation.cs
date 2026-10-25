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
    public static string NormalizeMac(string value) => value.Trim().Replace('-', ':').ToUpperInvariant();
    public static void Validate(Computer c)
    {
        if (c.Id == Guid.Empty || string.IsNullOrWhiteSpace(c.Name) || c.Name.Length > 120) throw new ArgumentException(L.T("podaj_nazwe_komputera_maksymalnie_120_znakow"));
        if (!IsHost(c.Host) || (c.SshHost.Length > 0 && !IsHost(c.SshHost))) throw new ArgumentException(L.T("podaj_poprawny_adres_ip_lub_nazwe_hosta_bez_portu_i_prefiksu_ssh"));
        if (!Regex.IsMatch(c.Mac, @"^([0-9A-F]{2}:){5}[0-9A-F]{2}$") || c.Mac == "00:00:00:00:00:00" || (Convert.ToByte(c.Mac[..2], 16) & 1) != 0) throw new ArgumentException(L.T("podaj_indywidualny_adres_mac_np_aa_bb_cc_dd_ee_fe"));
        if (c.SshPort is < 1 or > 65535 || c.WolPort is < 1 or > 65535) throw new ArgumentException(L.T("porty_musza_miescic_sie_w_zakresie_165535"));
        if (!IPAddress.TryParse(c.Broadcast, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.GetAddressBytes()[0] is >= 224 and <= 239) throw new ArgumentException(L.T("podaj_adres_rozgloszeniowy_ipv4_np_192_168_1_255"));
        if (c.TimeoutSeconds is < 3 or > 60) throw new ArgumentException(L.T("limit_czasu_polaczenia_musi_wynosic_360_sekund"));
        if (!new[] { "Windows", "Fedora", "Debian", "Inny Linux" }.Contains(c.System) || !new[] { "Hasło", "Klucz SSH" }.Contains(c.Auth) || !new[] { "direct", "sudo-n", "sudo-password" }.Contains(c.Elevation)) throw new ArgumentException(L.T("nieobslugiwany_profil_systemu_lub_logowania"));
        if (c.SshEnabled && c.Auth == "Klucz SSH" && string.IsNullOrWhiteSpace(c.KeyPath)) throw new ArgumentException(L.T("wskaz_plik_klucza_prywatnego_ssh"));
        if (c.UseCustomCommands)
        {
            foreach (var command in new[] { c.PowerOffCommand, c.RebootCommand })
            {
                if (string.IsNullOrWhiteSpace(command) || command.Length > 1024 || command.Any(char.IsControl)) throw new ArgumentException(L.T("wpisz_oba_wlasne_polecenia_ssh_kazde_w_jednej_linii_do_1024_znak"));
                if (c.System != "Windows" && c.CustomSudoPassword && !Regex.IsMatch(command.Trim(), @"^(?:/usr/bin/|/bin/)?sudo\s+(?:-[^\s]+\s+)*-S(?:\s|$)")) throw new ArgumentException(L.T("przesylanie_hasla_sudo_wymaga_polecenia_rozpoczynajacego_sie_od"));
            }
        }
        if (c.User.Contains('\n') || c.User.Contains('\r')) throw new ArgumentException(L.T("niepoprawna_nazwa_uzytkownika"));
    }
    public static bool IsHost(string host) => host.Length is > 0 and <= 253 && host == host.Trim() && !host.Any(char.IsWhiteSpace) && Uri.CheckHostName(host) != UriHostNameType.Unknown;
    public static void ValidateList(IEnumerable<Computer> items)
    {
        var ids = new HashSet<Guid>();
        foreach (var c in items) { Validate(c); if (!ids.Add(c.Id)) throw new InvalidDataException(L.T("powtorzony_identyfikator_urzadzenia")); }
    }
}
