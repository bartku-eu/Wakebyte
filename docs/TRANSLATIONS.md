# Tłumaczenia Wakebyte

Wszystkie napisy interfejsu i komunikaty aplikacji są w jednym pliku JSON na język. Źródła znajdują się w katalogu `localization/`:

- `localization/PL.json` — polski;
- `localization/EN_US.json` — angielski i język zapasowy.

W gotowym folderze aplikacji pliki są kopiowane jako `Lang/PL.json` i `Lang/EN_US.json` obok `Wakebyte.exe`; pliki można edytować bez rekompilacji.

## Dodanie języka

1. Skopiuj cały `EN_US.json`, np. do `DE.json`.
2. Zmień metadane `code`, `culture`, `name`, np. na `DE`, `de-DE`, `Deutsch`. `code` musi być unikalny; `culture` musi być poprawnym identyfikatorem kultury .NET.
3. Tłumacz tylko wartości wewnątrz `strings`. Klucze po lewej zostają bez zmian.
4. Zachowaj znaczniki `{0}`, `{1}`, `{2}` oraz sekwencje `\n`. Nie tłumacz poleceń systemowych, np. `whoami`, `sudo`, ani nazw produktów.
5. Zapisz poprawny JSON w UTF-8. Otwórz ponownie Ustawienia i wybierz nowy język. Ponowne uruchomienie aplikacji także wykryje plik.

```json
{
  "code": "DE",
  "culture": "de-DE",
  "name": "Deutsch",
  "strings": {
    "ustawienia": "Einstellungen",
    "anuluj": "Abbrechen"
  }
}
```

Przykład jest skrócony. Do pełnego tłumaczenia użyj całego pliku angielskiego. Brakujące klucze korzystają z angielskiego, a błędne znaczniki formatu powodują użycie angielskiej wersji komunikatu. Uszkodzone pliki i powtarzające się kody są pomijane; Ustawienia pokazują informację o problemie.

Opcja „System” wybiera dokładny język systemu, następnie pasujący język regionalny (np. `de-AT` → `de-DE`), a na końcu angielski. Wybrany język jest zapamiętywany i zmienia otwarty główny interfejs od razu. Dziennik wyświetla rozpoznane akcje i komunikaty w aktualnie wybranym języku. Nowe wpisy zachowują klucz tłumaczenia i argumenty, a standardowe starsze wpisy PL/EN są rozpoznawane przy odczycie. Oryginalny tekst pozostaje zapisany; nieznane starsze komunikaty i nazwy urządzeń nie są automatycznie zmieniane.

Dodając nowy napis w kodzie, dopisz ten sam klucz do obu podstawowych plików. XAML używa `{loc:Tr Key=ustawienia}`, C# — `L.T("ustawienia")` lub `L.F("klucz", argumenty)`. Testy sprawdzają zgodność kluczy i znaczników PL/EN.

## Nowe klucze: import/eksport, skan LAN, adres zapasowy i relay WOL

W ramach funkcji 1.0 dodano identyczne klucze do `localization/PL.json` i `localization/EN_US.json` (bez zmiany istniejących kluczy i placeholderów). Nowe napisy obejmują poniższe grupy.

**Adresy LAN i zapasowy (Tailscale) oraz aktywny endpoint:**

- `adres_zapasowy_musi_byc_inny_niz_adres_glowny`, `adres_zapasowy_tailscale_opcjonalnie`, `np_100_64_0_5_lub_nazwa_tailscale`
- `aktywny_adres_lan`, `aktywny_adres_zapasowy`, `brak_danych_o_aktywnym_adresie`, `uzyty_adres_ssh`

**Serwer pośredni WOL i szablon polecenia:**

- `serwer_posredni_wol`, `brak_wyslij_bezposrednio`, `brak_skonfigurowanego_serwera_posredniego`, `wskazany_serwer_posredni_nie_istnieje`
- `szablon_polecenia_na_serwerze_posrednim`, `wpisz_szablon_polecenia_posrednika_w_jednej_linii_do_1024_znak`, `polecenie_posrednika_jest_puste_lub_zawiera_znaki_kontrolne`, `placeholdery_broadcast_port_mac_mozna_uzywac_tylko_tych`
- `szablon_polecenia_posrednika_wymaga_placeholder_mac`, `szablon_polecenia_posrednika_zawiera_nieznany_placeholder`, `serwer_posredni_nie_moze_byc_tym_samym_urzadzeniem`, `petla_serwerow_posrednich`, `serwer_posredni_musi_miec_wlaczone_ssh`
- `bezposrednia_wysylka_nie_powiodla_sie_probuje_przez_posrednika`, `wake_on_lan_posrednik`, `wyslano_polecenie_wol_przez_posrednika`, `polecenie_posrednika_niepotwierdzone`, `serwer_posredni_wykonal_polecenie_wol`, `serwer_posredni_nie_znalazl_polecenia_wakeonlan`
- `usunac_serwer_posredni_uzywany_przez`, `usunieto_serwer_posredni_i_wyczyszczono_powiazania`, `usunieto_nieistniejace_powiazania_posrednika`

**Import i eksport konfiguracji:**

- `eksport_konfiguracji`, `eksportuj_konfiguracje`, `wyeksportowano_urzadzenia_do_pliku`, `brak_komputerow_do_eksportu`, `blad_eksportu`, `nie_udalo_sie_uzyskac_sciezki_wybranego_pliku`
- `import_konfiguracji`, `importuj_konfiguracje`, `importuj`, `import_konfiguracje_zakonczono`, `zaimportowano_konfiguracje`, `blad_importu`, `podsumowanie_importu`
- `import_nie_zawiera_hasel_ani_kluczy_zaufane_hosty_i_zapamietane_hasla_pozostaja_lokalne`, `import_pominieto_duplikat`, `import_usunieto_nieistniejace_powiazanie_posrednika`
- `nie_znaleziono_pliku_importu`, `niepoprawny_format_pliku_konfiguracji`, `nieobslugiwana_wersja_pliku_konfiguracji`, `plik_importu_jest_zbyt_duzy`, `plik_importu_zawiera_zbyt_wiele_urzadzen`

**Wspólne akcje kafelka:**

- `testuj` — krótka etykieta przycisku testu SSH w dolnym rzędzie kafelka

**Skanowanie sieci LAN i wspólne akcje okna skanu:**

- `skanowanie_sieci`, `skanowanie_sieci_lan`, `skanuj_siec`, `skanuj`, `skanowanie_wykrywa_tylko_prywatne_adresy_ipv4_w_lokalnej_podsieci`, `skanowanie_dozwolone_tylko_w_prywatnych_podsieciach`
- `interfejs_sieciowy`, `system_dodawanych_urzadzen`, `zakres_skanu`, `sprawdzono_adresy`, `anulowanie_skanowania`, `anulowano_skanowanie`, `blad_skanowania`
- `wybierz_podsiec_i_rozpocznij_skanowanie`, `brak_prywatnych_interfejsow_sieciowych`, `wybierz_co_najmniej_jedno_urzadzenie_do_dodania`, `dodaj_zaznaczone`, `dodano_urzadzenia_ze_skanu`, `nie_dodano_nowych_urzadzen_wszystkie_juz_istnieja`, `urzadzenia_ze_skanu_nie_sa_dodawane_automatycznie`
- `wykryte_urzadzenia`, `status`, `gotowy_do_dodania`, `juz_na_liscie`, `brak_adresu_mac`, `znaleziono_urzadzenia_w_sieci`, `nie_znaleziono_urzadzen_w_sieci`
- `nie_udalo_sie_odczytac_tablicy_arp`, `nie_udalo_sie_uruchomic_narzedzia_arp`, `nie_znaleziono_narzedzia_arp_w_systemie_windows`
- `wiecej_akcji`, `tak`, `nie`

## Nowe klucze: uproszczenie UX, trasa LAN/Tailscale, szablon relay i powiadomienia (Beta, 2026-12-26)

Dodano identyczne klucze w `localization/PL.json` i `localization/EN_US.json`, bez usuwania istniejących kluczy ani zmian istniejących placeholderów.

**Etykiety adresów i trasy:**

- `adres_lan`, `adres_tailscale_opcjonalnie` — etykiety pól adresu w edytorze (zachowane stare klucze `adres_zapasowy_*`).
- `tag_lan`, `tag_tailscale` — plakietka aktywnej trasy na kafelku (`LAN` / `TAILSCALE`); nie tłumaczyć na inne nazwy niż nazwa produktu.
- `sprawdzanie`, `sprawdzanie_statusu` — stan początkowy i trwającej sondy (`Sprawdzanie…`, `Sprawdzanie statusu…`).
- `poza_siecia_lan_skonfiguruj_serwer_posredni` — błąd WOL poza LAN bez skonfigurowanego relay.

**Globalny szablon relay i polecenia SSH:**

- `domyslny_szablon_polecenia_relay` — etykieta globalnego domyślnego szablonu w Ustawieniach.
- `placeholdery_ip_broadcast_port_mac_mozna_uzywac_tylko_tych` — podpowiedź z listą dozwolonych placeholderów `{mac}`, `{ip}`, `{broadcast}`, `{port}` i wymogiem `{mac}`.
- `komendy_ssh_wymagaja_sudo_bez_hasla_lub_bez_sudo` — wyjaśnienie, że polecenia są wykonywane dokładnie jak wpisano i wymagają sudo NOPASSWD lub komend bez sudo.
- `polecenia_ssh_musza_byc_w_jednej_linii_do_1024_znakow` — walidacja pól poleceń wyłączenia/restartu.

Uwaga: starsze klucze związane z dawnymi trybami sudo, własnymi komendami i zaszyfrowanym hasłem pozostają w plikach dla kompatybilności odczytu starszych wpisów dziennika, nawet jeśli bieżący interfejs ich nie używa.

## Nowe klucze: sekcja O aplikacji — developer, strona i GitHub (RC, 2026-12-30)

- `deweloper` — „Deweloper: BARTKU.EU” / „Developer: BARTKU.EU”.
- `strona_internetowa` — „Strona internetowa: bartku.eu” / „Website: bartku.eu”.
- `github` — „GitHub: github.bartku.eu” (identyczne PL/EN).
- Stary klucz `kod_zrodlowy_i_testowe_buildy_github_com_bartku-eu_wakebyte` pozostaje w plikach dla kompatybilności odczytu, ale nie jest już wyświetlany w sekcji O aplikacji.

## Nowe klucze: panel O aplikacji (Design §5.7, 2026-12-30)

- `opis_aplikacji` — krótki opis aplikacji w lewej części panelu.
- `tworca`, `wersja`, `build_label` — nagłówki pól i sekcji (`Twórca`/`Creator`, `Wersja`/`Version`, `Build`).
- `strona_link`, `github_link`, `facebook`, `x_serwis`, `wkrotce` — etykiety linków i nieaktywnych slotów social mediów.
- `otworz_strone_bartku`, `otworz_github_bartku` — tooltipy i nazwy dostępności aktywnych linków.
- `runtime_info` — przyciszona informacja techniczna pod panelem (`Runtime: {0}`).
