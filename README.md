<p align="center">
  <img src="assets/icons/wakebyte_logo.png" width="128" alt="Wakebyte" />
</p>

<h1 align="center">Wakebyte</h1>

<p align="center">
  <strong>PL:</strong> Klient LAN dla Windows — Wake-on-LAN (bezpośrednio lub przez SSH), wyłączanie i restart komputerów, skanowanie sieci oraz zarządzanie połączeniami i konfiguracją.<br />
  <strong>EN:</strong> A LAN client for Windows — Wake-on-LAN (directly or via SSH), remote shutdown and restart, network scanning and connection/configuration management.
</p>

<p align="center">
  Status: <strong>Beta</strong> · Build <strong>261226024</strong> · Windows 11 x64 (desktop + Surface Go 2 at 150%)
</p>

## Zrzuty ekranu / Screenshots

| Okno główne — ciemny / dark | Okno główne — jasny / light |
|:--:|:--:|
| <img src="docs/Screenshots/main-dark-pl.png" width="480" alt="Okno główne w ciemnym motywie"> | <img src="docs/Screenshots/main-light-pl.png" width="480" alt="Okno główne w jasnym motywie"> |

| Edycja komputera / Edit computer | Ustawienia / Settings |
|:--:|:--:|
| <img src="docs/Screenshots/editor-dark-pl.png" width="480" alt="Formularz edycji komputera"> | <img src="docs/Screenshots/settings-dark-pl.png" width="480" alt="Ustawienia w oknie głównym"> |

| Skan sieci / Network scan | Szeroka siatka / Wide grid |
|:--:|:--:|
| <img src="docs/Screenshots/scan-dark-pl.png" width="480" alt="Skan sieci"> | <img src="docs/Screenshots/main-grid-dark-pl.png" width="480" alt="Szeroka siatka kafelków"> |

Więcej widoków i wersja angielska: [docs/SCREENSHOTS.md](docs/SCREENSHOTS.md). Zrzuty pochodzą z rzeczywistych widoków Avalonii w trybie headless (Skia). / More views and the English UI: [docs/SCREENSHOTS.md](docs/SCREENSHOTS.md). Screenshots are headless renders of real Avalonia views.

## Funkcje / Features

### Polski

- **Komputery i akcje:** kafelki urządzeń z edycją, usuwaniem, testem SSH, wybudzaniem, restartem i wyłączaniem; polecenia shutdown/restart SSH edytowalne per urządzenie (bez automatycznego sudo).
- **Wake-on-LAN:** bezpośredni pakiet UDP lub relay przez inny host SSH z szablonem `wakeonlan -i {broadcast} -p {port} {mac}` i placeholderami `{mac}`, `{ip}`, `{broadcast}`, `{port}`; automatyczny wybór trasy LAN/Tailscale.
- **SSH i bezpieczeństwo:** hasło lub klucz, weryfikacja klucza hosta przy pierwszym połączeniu i blokada po zmianie, sekrety wyłącznie w Windows Credential Manager lub Linux Secret Service (nigdy w plikach konfiguracji).
- **Skanowanie LAN:** wyłącznie prywatne podsieci IPv4 (do `/24` i 254 adresów), ping + `arp -a`, opcjonalne rozwiązywanie nazw, wybór interfejsu i systemu, ręczne dodawanie zaznaczonych.
- **Import/eksport konfiguracji:** JSON `wakebyte.devices` v1 bez haseł, kluczy i known-hosts; scalanie po stabilnym `Id`, podsumowanie zmian i pomijanie duplikatów; limit 10 MB / 2000 urządzeń.
- **Interfejs:** motyw ciemny/jasny/systemowy, języki PL/EN/system (dodatkowe pliki tłumaczeń JSON), siatka kafelków, wąski pasek nawigacji, powiadomienia, dziennik działań, obsługa rysika i dotyku.

### English

- **Computers and actions:** device tiles with edit/delete, SSH test, wake, restart and power-off actions; per-device editable SSH shutdown/restart commands (no automatic sudo).
- **Wake-on-LAN:** direct UDP packet or relay through another SSH host with a template such as `wakeonlan -i {broadcast} -p {port} {mac}` and `{mac}`, `{ip}`, `{broadcast}`, `{port}` placeholders; automatic LAN/Tailscale route selection.
- **SSH and security:** password or key authentication, host-key verification on first connect and blocking after a key change; secrets only in Windows Credential Manager or Linux Secret Service (never in config files).
- **LAN scanning:** private IPv4 subnets only (capped at `/24` and 254 addresses), ping + `arp -a`, optional hostname resolution, interface and OS selection, manually adding selected devices.
- **Configuration import/export:** `wakebyte.devices` JSON v1 without passwords, keys or known-hosts; merge by stable `Id`, change summary and duplicate skipping; 10 MB / 2000-device limit.
- **Interface:** light/dark/system theme, PL/EN/system languages (extra JSON language files), tile grid, narrow navigation rail, toasts, activity log, pen and touch support.

## Technologia / Tech stack

| Obszar / Area | Szczegóły / Details |
| --- | --- |
| Język / Language | C# / .NET 10 |
| UI | Avalonia UI 12.1.4, własne kontrolki / custom controls |
| SSH | SSH.NET 2026.0.0 |
| Platforma / Platform | Windows 11 x64 (desktop + Surface Go 2 at 150%); Linux deferred |
| Testy / Tests | Python checks + local Paramiko/SSH fixture; 77/77 automated loopback/headless checks; owner accepted Windows/Surface results (2026-12-25) |
| Build | `YYMMDDNNN` w `build-state.json`; obecnie / current `Beta · Build 261226024` |

## Budowanie i testy / Build and tests

```powershell
.\tools\Build-Local.ps1
.\artifacts\build-<BuildID>\Wakebyte.exe
.\tools\Test-Local.ps1
```

**PL:** `Build-Local.ps1` przydziela Build ID, uruchamia testy, buduje Windows x64 Debug framework-dependent, podpisuje EXE lokalnym certyfikatem (jeśli jest dostępny), sprawdza start i zapisuje folder w `artifacts/build-<BuildID>/` z rotacją trzech najnowszych buildów. Wymagany .NET Runtime 10 x64. Na Linuksie `tools/build.sh` przygotowuje ten sam folder bez podpisu i smoke testu Windows. Skrypty `-NoSync` / `-SkipSigning` pozwalają pominąć synchronizację GitHub lub podpisywanie.

**EN:** `Build-Local.ps1` allocates a Build ID, runs tests, builds Windows x64 Debug framework-dependent, signs the EXE with a local certificate when available, smoke-checks startup and writes `artifacts/build-<BuildID>/` while keeping the three newest builds. Requires .NET Runtime 10 x64. On Linux, `tools/build.sh` prepares the same folder without signing or the Windows smoke test. `-NoSync` / `-SkipSigning` skip GitHub sync or signing.

## Ograniczenia / Limitations

- **PL:** Windows 11 x64 jest jedynym wspieranym celem; Linux jest odłożony do czasu po RTM. Testy na fizycznym urządzeniu i Surface Go 2 zostały zaakceptowane przez właściciela, ale przed wydaniem nadal zalecane jest ręczne sprawdzenie skanu, relay, powiadomień i rysika. Hasła sudo nie są zapisywane; konto musi mieć NOPASSWD dla wybranych poleceń. Brak instalatora i podpisu publicznego.
- **EN:** Windows 11 x64 is the only supported target; Linux is deferred until after RTM. Real-device and Surface Go 2 tests were accepted by the owner, but manual checks of scanning, relay, notifications and pen input are still recommended before release. sudo passwords are not stored; the account needs NOPASSWD for the chosen commands. No installer or public code signing yet.

## Dokumentacja / Documentation

[Project.md](Project.md) · [Release.md](Release.md) · [Structure.md](Structure.md) · [Github.md](Github.md) · [Design.md](Design.md) · [docs/SCREENSHOTS.md](docs/SCREENSHOTS.md) · [docs/TRANSLATIONS.md](docs/TRANSLATIONS.md) · [TESTY-URZADZENIE.md](TESTY-URZADZENIE.md) · [tests/Wakebyte.Checks/RESULTS.md](tests/Wakebyte.Checks/RESULTS.md)

## Licencja / License

MIT — zobacz [LICENSE](LICENSE). / MIT — see [LICENSE](LICENSE).

© 2026 Bartosz Kuźduba · [github.com/bartku-eu](https://github.com/bartku-eu)
