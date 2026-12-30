<p align="center">
  <img src="assets/icons/wakebyte_logo.png" width="128" alt="Wakebyte" />
</p>

<h1 align="center">Wakebyte</h1>

<p align="center">
  Klient LAN dla Windows — Wake-on-LAN (bezpośrednio lub przez SSH), wyłączanie i restart komputerów, skanowanie sieci oraz zarządzanie połączeniami i konfiguracją.
</p>

<p align="center">
  Status: <strong>RC</strong> · Build <strong>261230013</strong> · Windows 11 x64 (desktop + Surface Go 2 przy 150%)
</p>

<p align="center">
  <a href="README.md">English</a>
</p>

## Zrzuty ekranu

| Okno główne — ciemny | Okno główne — jasny |
|:--:|:--:|
| <img src="docs/Screenshots/main-dark-pl.png" width="480" alt="Okno główne w ciemnym motywie"> | <img src="docs/Screenshots/main-light-pl.png" width="480" alt="Okno główne w jasnym motywie"> |

| Edycja komputera | Ustawienia |
|:--:|:--:|
| <img src="docs/Screenshots/editor-dark-pl.png" width="480" alt="Formularz edycji komputera"> | <img src="docs/Screenshots/settings-dark-pl.png" width="480" alt="Ustawienia w oknie głównym"> |

| Skan sieci | Szeroka siatka |
|:--:|:--:|
| <img src="docs/Screenshots/scan-dark-pl.png" width="480" alt="Skan sieci"> | <img src="docs/Screenshots/main-grid-dark-pl.png" width="480" alt="Szeroka siatka kafelków"> |

Więcej widoków i wersja angielska: [docs/SCREENSHOTS.md](docs/SCREENSHOTS.md). Zrzuty pochodzą z rzeczywistych widoków Avalonii w trybie headless (Skia).

## Funkcje

- **Komputery i akcje:** kafelki urządzeń z edycją, usuwaniem, testem SSH, wybudzaniem, restartem i wyłączaniem; polecenia shutdown/restart SSH edytowalne per urządzenie (bez automatycznego sudo).
- **Wake-on-LAN:** bezpośredni pakiet UDP lub relay przez inny host SSH z szablonem `wakeonlan -i {broadcast} -p {port} {mac}` i placeholderami `{mac}`, `{ip}`, `{broadcast}`, `{port}`; automatyczny wybór trasy LAN/Tailscale.
- **SSH i bezpieczeństwo:** hasło lub klucz, weryfikacja klucza hosta przy pierwszym połączeniu i blokada po zmianie, sekrety wyłącznie w Windows Credential Manager lub Linux Secret Service (nigdy w plikach konfiguracji).
- **Skanowanie LAN:** wyłącznie prywatne podsieci IPv4 (do `/24` i 254 adresów), ping + `arp -a`, opcjonalne rozwiązywanie nazw, wybór interfejsu i systemu, ręczne dodawanie zaznaczonych.
- **Import/eksport konfiguracji:** JSON `wakebyte.devices` v1 bez haseł, kluczy i known-hosts; scalanie po stabilnym `Id`, podsumowanie zmian i pomijanie duplikatów; limit 10 MB / 2000 urządzeń.
- **Interfejs:** motyw ciemny/jasny/systemowy, języki PL/EN/system (dodatkowe pliki tłumaczeń JSON), siatka kafelków, wąski pasek nawigacji, powiadomienia, dziennik działań, obsługa rysika i dotyku.

## Wydania

Aktualny prerelease: **[Wakebyte RC · Build 261230013](https://github.com/bartku-eu/Wakebyte/releases/tag/rc-261230013)** — Windows 11 x64.

| Paczka | Co zawiera | Wymagania |
| --- | --- | --- |
| [Wakebyte-RC-261230013-Windows-x64-Framework-Dependent-requires-NET-10-Runtime.zip](https://github.com/bartku-eu/Wakebyte/releases/download/rc-261230013/Wakebyte-RC-261230013-Windows-x64-Framework-Dependent-requires-NET-10-Runtime.zip) | Sama aplikacja; korzysta z zainstalowanego środowiska .NET | Zainstalowany .NET 10 Runtime (x64) |
| [Wakebyte-RC-261230013-Windows-x64-Self-Contained-includes-NET-10.zip](https://github.com/bartku-eu/Wakebyte/releases/download/rc-261230013/Wakebyte-RC-261230013-Windows-x64-Self-Contained-includes-NET-10.zip) | Aplikacja z dołączonym pełnym środowiskiem .NET 10 | Brak — wystarczy rozpakować i uruchomić `Wakebyte.exe` |

Każdy ZIP zawiera jeden czytelnie nazwany folder z `Wakebyte.exe`, `Lang/`, `LICENSES/`, `START.txt` i `SHA256SUMS.txt`; wystarczy rozpakować go do zapisywalnego folderu i uruchomić `Wakebyte.exe`. Sumy SHA-256 i opis wydania znajdują się na stronie GitHub Release. Te budowy RC są cross-published i niepodpisane, więc Windows SmartScreen może wyświetlić ostrzeżenie przy pierwszym uruchomieniu.

## Technologia

| Obszar | Szczegóły |
| --- | --- |
| Język | C# / .NET 10 |
| UI | Avalonia UI 12.1.4, własne kontrolki |
| SSH | SSH.NET 2026.0.0 |
| Platforma | Windows 11 x64 (desktop + Surface Go 2 przy 150%); Linux odłożony |
| Testy | Testy konsolowe C# + lokalny fixture Paramiko/SSH; 78/78 automatycznych testów loopback/headless; zaakceptowane przez właściciela wyniki Windows/Surface (2026-12-25) |
| Build | `YYMMDDNNN` w `build-state.json`; obecnie `RC · Build 261230013` |

## Budowanie i testy

```powershell
.\tools\Build-Local.ps1
.\artifacts\build-<BuildID>\Wakebyte.exe
.\tools\Test-Local.ps1
```

`Build-Local.ps1` przydziela Build ID, uruchamia testy, buduje płaski folder Windows x64 Debug framework-dependent (EXE, DLL, `.deps.json`, `.runtimeconfig.json` i zależności obok EXE; zostają `Lang/` i `LICENSES/`), podpisuje EXE i DLL w katalogu głównym lokalnym certyfikatem (jeśli jest dostępny), sprawdza start i zapisuje folder w `artifacts/build-<BuildID>/` z rotacją trzech najnowszych buildów. Wymagany .NET Runtime 10 x64. Na Linuksie `tools/build.sh` przygotowuje ten sam folder bez podpisu i smoke testu Windows. Skrypty `-NoSync` / `-SkipSigning` pozwalają pominąć synchronizację GitHub lub podpisywanie. Paczki RC: `tools/Build-RC.ps1` (Windows, podpis i smoke test) lub `tools/build-rc.sh` (Linux cross-publish, bez podpisu) tworzą oba warianty Windows x64 w `Releases/Wakebyte-RC-<BuildID>/` z sumami SHA-256.

## Ograniczenia

- Windows 11 x64 jest jedynym wspieranym celem; Linux jest odłożony do czasu po RTM. Testy na fizycznym urządzeniu i Surface Go 2 zostały zaakceptowane przez właściciela, ale przed wydaniem nadal zalecane jest ręczne sprawdzenie skanu, relay, powiadomień i rysika. Hasła sudo nie są zapisywane; konto musi mieć NOPASSWD dla wybranych poleceń. Brak instalatora i podpisu publicznego.

## Dokumentacja

[Project.md](Project.md) · [Release.md](Release.md) · [Structure.md](Structure.md) · [Github.md](Github.md) · [Design.md](Design.md) · [docs/SCREENSHOTS.md](docs/SCREENSHOTS.md) · [docs/TRANSLATIONS.md](docs/TRANSLATIONS.md) · [TESTY-URZADZENIE.md](TESTY-URZADZENIE.md) · [tests/Wakebyte.Checks/RESULTS.md](tests/Wakebyte.Checks/RESULTS.md)

## Licencja

MIT — zobacz [LICENSE](LICENSE).

© 2026 BARTKU.EU · [bartku.eu](https://bartku.eu) · [github.bartku.eu](https://github.bartku.eu)
