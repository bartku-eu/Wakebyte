# Project.md — Wakebyte Application Specification

> Universal working rules: `AGENTS.md`. Release rules: `Release.md`. File layout: `Structure.md`. GitHub rules: `Github.md`. Visual standards: `Design.md`. Toolchain: `Environment.md`; Avalonia profile: `profiles/avalonia.md`.

## 1. Application identity

- **Application name:** Wakebyte
- **Working name / codename:** Wakebyte
- **Short description:** Desktopowy klient LAN dla Windows do zarządzania zapisanymi komputerami: Wake-on-LAN (także przez serwer pośredni SSH), status hosta/SSH, zdalne wyłączenie i restart przez SSH.
- **One-sentence purpose:** Zdalne budzenie, sprawdzanie dostępności oraz wyłączanie/restartowanie komputerów w sieci lokalnej i przez Tailscale z jednego, bezpiecznego interfejsu.
- **Problem being solved:** Wygodne i bezpieczne zarządzanie zasilaniem komputerów bez fizycznego dostępu, z priorytetem LAN, adresem zapasowym i automatycznym wyborem trasy Wake-on-LAN.
- **Target users:** Właściciel/administrator domowej lub małej sieci LAN; użytkownicy Windows 11 (desktop oraz tablet Surface Go 2 przy skalowaniu 150%).
- **Owner's intended use:** Codzienne zarządzanie serwerami i komputerami w sieci lokalnej oraz zdalnie przez Tailscale.
- **Starting phase / Build ID:** RC / Build ID `YYMMDDNNN` przydzielany przez `tools/allocate_build_id.py` i zapisywany w wersjonowanym `build-state.json`. Brak produktowego SemVer `0.x` przed RTM; pierwszy RTM to `1.0.0` (do zatwierdzenia przez właściciela).
- **Branding/logo supplied:** `assets/icons/wakebyte_logo.ico`, `assets/icons/wakebyte_logo.png`.
- **Reference applications/products:** Portside Mobile (rozwiązanie adresu zapasowego i relay WOL).

## 2. Scope and goals

### 2.1 Main goals
- Przechowywanie i edycja listy urządzeń LAN.
- Wake-on-LAN bezpośredni oraz przez serwer pośredni SSH.
- Sprawdzanie dostępności hosta i SSH, także przez adres zapasowy (np. Tailscale).
- Zdalne wyłączenie i restart przez SSH.
- Import/eksport konfiguracji bez sekretów oraz skanowanie prywatnej sieci LAN.
- Dziennik działań, ustawienia motywu i języka, tłumaczenia PL/EN_US i dodatkowe JSON-y.

### 2.2 Must-have features (wdrożone)
- Lista, dodawanie, edycja i usuwanie urządzeń; stabilny `Id` i atomowy zapis JSON.
- Wake-on-LAN bezpośredni (UDP broadcast) i przez serwer pośredni SSH z globalnym domyślnym szablonem (Ustawienia) i opcjonalnym nadpisaniem per serwer; domyślnie `wakeonlan -i {broadcast} -p {port} {mac}`, placeholdery `{mac}`, `{ip}`, `{broadcast}`, `{port}` (`{mac}` wymagany).
- Automatyczny wybór trasy WOL: lokalna prywatna podsieć → bezpośrednio; poza podsiecią z relay → relay; błąd sieciowy przy skonfigurowanym relay → próba przez relay; poza LAN bez relay → czytelny błąd; brak ręcznego przełącznika.
- Dual-address: `Adres LAN` (`Host`) + opcjonalny `Adres Tailscale` (`FallbackHost`); start z `Sprawdzanie…` i natychmiastową sondą obu adresów, potem odświeżanie okresowe; priorytet LAN, plakietka trasy `LAN`/`TAILSCALE` na kafelku, SSH z fallbackiem tylko po błędzie połączenia. Legacy `SshHost` pozostaje w danych, bez osobnego pola UI.
- SSH: hasło lub klucz, `whoami` w teście, zawsze edytowalne polecenia wyłączenia i restartu wykonywane dokładnie jak wpisano (domyślnie Windows `shutdown.exe /s /t 0` / `/r /t 0`, Linux `sudo poweroff` / `sudo systemctl reboot`); bez trybów sudo i hasła na stdin, wymagane NOPASSWD lub polecenia bez sudo; zaufanie klucza hosta per endpoint, bezpieczny magazyn poświadczeń.
- Status hosta i SSH, obserwacja po operacjach, dziennik do 500 wpisów z tłumaczeniem.
- Pływające powiadomienia (toasty) zamiast górnego panelu operacji i informacyjnych `Dialogs.Info`: postęp z czasem i anulowaniem, sukces ~4–5 s, błąd ~10 s z zamknięciem i szczegółami w dzienniku; potwierdzenia, logowanie i klucz hosta pozostają modalne.
- Import/eksport konfiguracji w formacie `wakebyte.devices` v1: scalanie po `Id`, pomijanie duplikatów MAC/host, czyszczenie brakujących powiązań relay, bez sekretów/znanych hostów/ustawień/dziennika; limity 10 MB / 2000 urządzeń.
- Skaner LAN na Windows x64 bez admina: prywatne podsieci IPv4, limit `/24` i 254 adresów, ping + `arp -a`, oznaczenie już dodanych, wybór systemu dodawanych urządzeń, anulowanie.
- Ostrzeżenie przy usuwaniu serwera pośredniego z listą zależnych urządzeń (Tak czyści powiązania i usuwa, Nie anuluje).
- Motywy Dark/Light/System; języki PL/EN_US/System i dodatkowe pliki JSON; ekran O aplikacji z fazą i Build ID.

### 2.3 Should-have features
- Responsywna siatka kafelków i liczniki działające jako filtry.
- Własna belka okna z obsługą myszy, dotyku i pióra; minimalizacja/maksymalizacja/przywracanie.
- Znikające, cienkie paski przewijania i spójne okna dialogowe.
- Tłumaczenie komunikatów dziennika na aktualnie wybrany język.

### 2.4 Later / out of scope
- Linux: budowanie, testy, poprawki, paczki i wsparcie Secret Service/`secret-tool` są odłożone na przyszłość; możliwy update po RTM.
- Instalator Windows (`.exe`/`.msi`), publiczny GitHub Release, licencja aplikacji i auto-update — wymagają decyzji właściciela.
- Zdalne operacje inne niż test `whoami`, power off i reboot.

### 2.5 Success definition
Użytkownik może dodać lub zaimportować komputer, wybudzić go (bezpośrednio lub przez relay), sprawdzić status hosta/SSH przez adres główny lub zapasowy i wykonać power off/reboot przez SSH bez utraty danych ani wycieku sekretów.

## 3. Users and workflows

- Jeden typ użytkownika: właściciel/administrator; brak ról wieloużytkownikowych.
- Główne workflow: dodanie/import/skan urządzenia → test SSH → WOL/power off/reboot → obserwacja statusu → przegląd dziennika.
- Konfiguracja i poświadczenia nie trafiają do repozytorium ani folderu aplikacji; dane użytkownika są poza checkoutem.

## 4. Functional specification

Zob. `README.md` (sekcje funkcji), `docs/TRANSLATIONS.md`, `tests/Wakebyte.Checks/FeatureChecks.cs`, `tests/Wakebyte.Checks/FeatureExtensionChecks.cs`, `tests/Wakebyte.Checks/UiChecks.cs` i kod w `src/Wakebyte/`.

Najważniejsze moduły: `Computer`, `DeviceValidation`, `DataStore`, `NetworkProbe`, `LocalNetworks`, `WakeRouteResolver`, `RelayCommandResolver`, `NetworkScanner`, `DeviceTransferService`, `SshService`, `SshWorkflow`, `KnownHosts`, `CredentialVault`, `Localizer`, `SettingsService`, `MainWindow` (widoki komputerów, dziennika i ustawień), `ComputerEditor`, `ScanWindow`, `Dialogs`, `BorderlessFrame`.

## 5. UI and visual specification

### 5.1 Overall UI direction
- Ciemny/Jasny/System, ciemny jako domyślny wybór; zielony akcent, własna belka 36 DIP. Okna korzystają z natywnego rozszerzonego obszaru klienta: na Windows 11 DWM rysuje ramkę, cień i zaokrąglone rogi, a w headless okna pozostają prostokątne.
- Karty, panele, przyciski, pola tekstowe, listy rozwijane i elementy list mają promień 4 DIP; karty urządzeń używają paddingu 16/12 DIP (poziomo 16, pionowo 12). Plakietki tras mają promień 3 DIP, a pasek przewijania pozostaje cienkim, zaokrąglonym uchwytem.
- Kafelki urządzeń: ikona, nazwa, wspólny wiersz statusu hosta/SSH, adres LAN, MAC, system i plakietka aktywnej trasy `LAN`/`TAILSCALE` oraz akcje.
- Siatka urządzeń: minimalna szerokość kafelka 300 DIP, stały odstęp 12 DIP, automatyczna wysokość wiersza i równanie kafelków w rzędzie.
- Prawy górny róg kafelka: ikonowe przyciski edycji i usunięcia. Dolny rząd tworzą cztery równe, responsywne przyciski o wysokości 36 DIP, wypełniające całą szerokość od lewej do prawej: Wybudź, Restart, Wyłącz, Testuj (stałe odstępy 8 px, bez pustej przerwy przed Testuj); zawartość przycisków skaluje się na wąskim kafelku (`Viewbox` DownOnly), pozostając w jednym rzędzie.
- System jest delikatnym dopiskiem obok IP, MAC i plakietki trasy, zawijanym na wąskim kafelku; po najechaniu na adres widać aktywny endpoint.
- Pole wyszukiwania jest na górze strony komputerów (w miejscu usuniętego zielonego panelu informacyjnego), a pod nim drobna etykieta liczby wyników; wyszukiwanie obejmuje nazwę, host, adres zapasowy, MAC i nazwę serwera pośredniego.
- Liczniki pod wyszukiwaniem filtrują listę (Wszystkie/Dostępne/Niepotwierdzone), aktywny ma zieloną ramkę.
- Statyczny zielony baner informacyjny został usunięty; warunkowy panel ostrzeżeń/błędów (`StatusBanner`) jest domyślnie ukryty i pokazuje się tylko przy błędzie odczytu/zapisu, nieczytelnym dzienniku lub odzyskiwaniu danych.
- Po lewej stronie „Dodaj komputer” znajdują się trzy ikonowe akcje: skan, import, eksport (z podpowiedziami i nazwami dostępności); nie ma menu `⋯`.

### 5.2 Navigation model
- Belka aplikacji 36 DIP rozciąga się nad całą szerokością: po lewej logo `wakebyte` i nazwa, po prawej przyciski okna. Poniżej belki znajduje się lewy pasek z pozycjami Komputery, Dziennik działań, Ustawienia; poniżej 900 DIP zwija się do ikon wycentrowanych w przyciskach. Na dole zostaje wyłącznie wersja/Build ID (bez dekoracyjnego panelu „Sieć lokalna / Twój pulpit sterowania LAN”).
- Dziennik działań i Ustawienia są stronami w głównym oknie i zastępują widok komputerów; aktywna strona jest podświetlona w pasku bocznym, a akcje nagłówka są widoczne tylko na stronie komputerów.
- Wąskie okno: akcje nagłówka przechodzą do kolejnego wiersza, zawartość się przewija, a marka w belce pozostaje widoczna.

### 5.3 Views and screens
- `MainWindow`: strona komputerów (pole wyszukiwania na górze, warunkowy panel ostrzeżeń, liczniki-filtry, lista kafelków, nakładka pływających powiadomień), strona dziennika działań i strona ustawień (motyw, język, domyślny szablon relay, wspólny `AboutPanel`), wspólna stopka; brak górnego panelu operacji.
- `ComputerEditor`: dane podstawowe, `Adres LAN`, `Adres Tailscale (opcjonalnie)`, system, ikona, sekcja Wake-on-LAN z serwerem pośrednim i szablonem polecenia (domyślnie z globalnego szablonu), SSH, zawsze widoczne pola poleceń wyłączenia i restartu, test SSH, przycisk „Usuń zapamiętane dane logowania” w trybie edycji.
- `ToastStack`/`ToastItem`: pływające powiadomienia z automatycznym zamykaniem, przyciskiem zamknięcia oraz czasem i anulowaniem dla operacji w toku.
- `AboutPanel`: współdzielony panel O aplikacji używany w stronie Ustawienia i w `SettingsWindow`; dwupanelowa karta 4 DIP z separatorem 1 DIP (poniżej 560 DIP układ pionowy), osobne pola Wersja/Build, aktywnymi linkami bartku.eu/GitHub, nieaktywnymi Facebook/X oraz przyciszonymi informacjami technicznymi pod panelem.
- `ScanWindow`: wybór interfejsu/systemu, skan/stop, postęp, lista wyników z zaznaczeniem i oznaczeniem „Już na liście”.
- `Dialogs`: potwierdzenia (w tym Tak/Nie przy usuwaniu relay), logowanie SSH i błędy logowania; informacyjne i operacyjne komunikaty są toastami.

### 5.4 Dialogs, menus and overlays
- Własna belka 36 DIP wszystkich okien na natywnym rozszerzonym obszarze klienta (`ExtendClientAreaToDecorationsHint`, `NoChrome`); bez własnej ramki i clipu narożników. Esc zamyka otwarte dialogi, pierwszy Esc zamyka otwartą listę rozwijaną. Ustawienia zapisuje się przyciskiem „Zapisz” na stronie ustawień.
- Dialogi mieszczą się na małych ekranach i mają przewijaną treść; przyciski akcji pozostają dostępne.

### 5.5 UI interactions
- Przesuwanie belką/logo, zmiana rozmiaru krawędziami i narożnikiem dla myszy, dotyku i rysika Surface Pen (pióro nie wymaga `IsPrimary`, własny capture pointera, większa strefa chwytu pióra); najechanie kursorem lub rysikiem na krawędź/narożnik pokazuje kursor zmiany rozmiaru. Maksymalizacja/przywracanie zachowuje rozmiar i pozycję.
- Minimalne okno główne: 420 × 360 DIP; początkowe 1160 × 740 DIP.

### 5.6 Project-specific design exceptions
- **Minimum 420 × 360 DIP** zamiast baseline 640 × 420 — małe ekrany i Surface Go 2.
- **Początkowe 1160 × 740 DIP** zamiast 1000 × 680.
- **Belka 36 DIP** zamiast 40.
- **Narożniki okien i dialogów:** natywne zaokrąglenie DWM na Windows 11 (brak własnego promienia i clipu; headless pozostaje prostokątny).
- **Karty, panele i kontrolki 4 DIP** zamiast baseline 10 DIP (kontrolki zamiast domyślnych 6–8 DIP); plakietki 3 DIP.
- **Tytuły stron 26/25 DIP** zamiast 22.
- **Ikony kafelków 24 DIP**; pasek boczny poniżej 900 DIP tylko ikonowy, z zachowaniem pełnego trybu na szerszym oknie.
- Uzasadnienie: czytelność na Surface Go 2 przy 150% skali i obsługa dotyku/pióra; odchylenia są celowe i spójne w całej aplikacji.

## 6. Data, storage and integrations

- Dane: `%LOCALAPPDATA%\Wakebyte` na Windows (Linux: `LocalApplicationData`, odłożone).
- `computers.json` (urządzenia, `Id`, `Host`, `FallbackHost`, legacy `SshHost`/`Elevation`/`UseCustomCommands`/`CustomSudoPassword` zachowane do kompatybilności, `PowerOffCommand`, `RebootCommand`, `RelayHostId`, `RelayCommand`, bez haseł/statusów runtime), `known-hosts.json` (endpoint → odcisk), `activity.json` (do 500 wpisów z kluczem/argumentami tłumaczenia), `settings.json` (motyw/język/domyślny `RelayCommand`), kopie `.bak` i `.corrupt-*`.
- Zapis atomowy; uszkodzony oryginał nie jest nadpisywany automatycznie.
- Sekrety: Windows Credential Manager (P/Invoke) albo Linux Secret Service przez `/usr/bin/secret-tool` (odłożone); Wakebyte nie zbiera ani nie zapisuje hasła sudo.
- Import/eksport: format `wakebyte.devices` v1, import scala po `Id`, zachowuje lokalny `RememberSecret`, czyści brakujące `RelayHostId`; plik nie zawiera haseł, kluczy, znanych hostów, ustawień ani dziennika.
- Skan LAN: wyłącznie Windows x64, prywatne IPv4, bez admina i surowych gniazd; `Process` uruchamia systemowe `arp.exe` z `CreateNoWindow`; loopback i tunele pomijane.
- Brak integracji chmurowych; Tailscale jest używany wyłącznie jako adres hosta (IP/MagicDNS), bez API.

## 7. Settings and localization

- Ustawienia: motyw (Dark/Light/System), język (PL/EN_US/System + dodatkowe pliki JSON) i domyślny szablon polecenia relay WOL; zapis w `settings.json`.
- Tłumaczenia: źródła `localization/PL.json` i `localization/EN_US.json`, w gotowym folderze `Lang`. Klucze i placeholdery muszą być identyczne; szczegóły i wykaz nowych kluczy w `docs/TRANSLATIONS.md`.
- Dziennik zachowuje oryginalny tekst i klucz/argumenty; nowe i starsze wpisy są tłumaczone.

## 8. About and creator information

- O aplikacji: wspólny `AboutPanel` w Ustawieniach i `SettingsWindow`; karta 4 DIP z separatorem 1 DIP (pionowo poniżej 560 DIP), logo/nazwa/opis, osobne pola Wersja (`BuildInfo.VersionDisplay`) i Build (`BuildInfo.BuildId`), twórca `BARTKU.EU`, aktywne linki `https://bartku.eu` i `https://github.bartku.eu` z ikoną/tooltipem/nazwą dostępności, nieaktywne Facebook/X (`wkrótce`/`Coming soon`), copyright `© {rok} BARTKU.EU`.
- Creator/social/support: `BARTKU.EU` (bez nazwy „BARTKU DEV STUDIO”); inne social media pozostają nieaktywnymi placeholderami bez wymyślonych URL-i. Informacje techniczne (runtime, język) są przyciszone pod panelem.

## 9. Technology and architecture

- C# / .NET 10 (`net10.0`), Avalonia 12.1.4 (`Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`), SSH.NET 2026.0.0.
- Testy: `tests/Wakebyte.Checks` (konsolowy runner, fixture Paramiko `ssh_fixture.py`, Avalonia.Headless ze Skia).
- Warstwy: model/UI, `DataStore`/JSON, sieć (`NetworkProbe`, `LocalNetworks`, `NetworkScanner`, `WakeOnLan`), SSH/relay (`SshService`, `SshWorkflow`, `KnownHosts`, `RelayCommandResolver`), sekrety (`CredentialVault`), lokalizacja/ustawienia.
- Build identity: `tools/allocate_build_id.py`, `build-state.json`, MSBuild target `AllocateBuildId` w `Wakebyte.csproj`, `BuildInfo`.
- `src/Wakebyte/Wakebyte.csproj` używa standardowej płaskiej publikacji framework-dependent: `Wakebyte.exe`, `Wakebyte.dll`, `.deps.json`, `.runtimeconfig.json` i zależności leżą obok EXE; nie ma folderu `lib`. `Lang/` i `LICENSES/` pozostają zasobami obok EXE, a `Localizer` ładuje tłumaczenia wyłącznie z `Path.Combine(AppContext.BaseDirectory, "Lang")`.

## 10. Platforms and deployment

- **Główny cel:** Windows 11 x64 — desktop oraz Surface Go 2 przy skalowaniu 150% (dotyk, rysik, orientacja, klawiatura ekranowa).
- **Linux:** całkowicie odłożony; brak buildów, testów, poprawek i paczek w cyklu 1.0. Możliwy update po RTM.
- **Standardowe buildy deweloperskie:** `tools/Build-Local.ps1` (Windows) lub `tools/build.sh` (agent Linux/cross-publish): Windows x64 Debug framework-dependent w `artifacts/build-<BuildID>/`, rotacja 3 najnowszych folderów, logi/manifesty w `opencode/wakebyte-build-logs/`. Bez ZIP-ów.
- **Paczka RC:** `tools/Build-RC.ps1` (Windows) lub `tools/build-rc.sh` (Linux cross-publish) tworzy `Releases/Wakebyte-RC-<BuildID>/` z wariantami Windows x64 framework-dependent i self-contained, `Lang/`, `LICENSES/`, `START.txt` i sumami SHA-256; wersja Linux jest niepodpisana i wymaga smoke testu na Windows.
- **Wymaganie runtime:** framework-dependent wymaga .NET Runtime 10 x64 (`Microsoft.NETCore.App`), nie .NET Framework 4.x.
- **RTM:** na wyraźne zamówienie `tools/Build-RTM.ps1` tworzy `artifacts/RTM-<version>/` z wariantami framework-dependent i self-contained, podpisem lokalnym, smoke testem i SHA-256; brak automatycznego publikowania.
- Brak instalatora i auto-update w obecnym zakresie.

## 11. Supplied assets and references

| Asset | Use |
|---|---|
| `assets/icons/wakebyte_logo.ico` | ApplicationIcon, ikona okna |
| `assets/icons/wakebyte_logo.png` | logo w belce/pasku bocznym i zasobach Avalonia |
| `localization/PL.json`, `localization/EN_US.json` | źródła tłumaczeń (kopiowane do `Lang`) |
| `src/Wakebyte/Themes/*.axaml` | palety i selektory motywu |
| `tools/build-support/licenses/*` | wymagane notice'y licencji |
| `docs/Screenshots/` | zrzuty ekranu z Avalonia.Headless |

## 12. Development stages

| Stage | Phase | Goal | Deliverables | Acceptance criteria |
|---|---|---|---|---|
| 1 | Pre-Alpha | Powłoka Avalonia i pierwsze okno | prototyp UI | kompilacja, render headless |
| 2 | Alpha | Urządzenia, WOL, probe, zapis | funkcje bazowe | testy loopback/UI |
| 3 | Beta | SSH, import/eksport, skan LAN, adres zapasowy, relay WOL, tłumaczenia | kod + testy + docs + zrzuty | pełne testy, build bez ostrzeżeń, przegląd zrzutów |
| 4 | RC | Stabilizacja Windows 11 / Surface Go 2 150% | wybrany zestaw testowy | brak krytycznych defektów, weryfikacja właściciela |
| 5 | RTM | 1.0.0 | paczki i release notes | jawna akceptacja i publikacja właściciela |

## 13. Acceptance criteria

- Build Debug/Release bez błędów i ostrzeżeń; Build ID przydzielony i zgodny z `build-state.json`.
- Pełne testy loopback + headless UI przechodzą (78/78 w bieżącym cyklu; szczegóły w `tests/Wakebyte.Checks/RESULTS.md` i raporcie etapu).
- Brak regresji istniejących funkcji WOL/SSH/logów/ustawień; brak realnych operacji power off/reboot w testach.
- Zrzuty ekranu odświeżone i sprawdzone; nowe widoki (ikony nagłówka, kafelki z akcjami i plakietką `LAN`/`TAILSCALE`, wyszukiwanie na górze zamiast zielonego panelu, dziennik i ustawienia w głównym oknie z szablonem relay, edytor z uproszczonym SSH/poleceniami, skaner, okno 420 × 360) bez przycinania.
- Wszystkie teksty PL/EN zgodne kluczami i placeholderami; nowe klucze opisane w `docs/TRANSLATIONS.md`.
- Dokumentacja i ścieżki po migracji aktualne; brak odwołań do starych `Tests/`, `scripts/`, `Documentation/`, `Lang/` jako źródła i `docs/handoff/handoff`.
- Windows/Surface: faza RC (`RC · Build 261230013`) przygotowana 2026-12-30; wyniki wcześniejszych testów Windows i Surface Go 2 potwierdzone przez właściciela jako zadowalające (2026-12-25), a weryfikacja natywna pozostaje do potwierdzenia przed RTM.

## 14. Known issues, assumptions and open decisions

- Linux GUI, buildy i paczki nie są weryfikowane; kod ścieżek Linux pozostaje, ale wsparcie Linux jest odłożone.
- Wyniki wcześniejszych testów Windows i Surface Go 2 zostały potwierdzone przez właściciela jako zadowalające (2026-12-25) i nie stanowią już otwartego ryzyka dla istniejących funkcji.
- Certyfikat podpisu lokalny (magazyn Windows); zaufanie na innych komputerach wymaga osobnego sprawdzenia.
- Headless nie weryfikuje natywnej belki/DPI/dotyku ani kompozycji systemowej; nowe funkcje (skan LAN, adres zapasowy/Tailscale, relay WOL, import/eksport) wymagają ręcznego sprawdzenia na Windows 11 i Surface Go 2 150% przed RTM.
- Instalator Windows, licencja aplikacji, publiczny release i ewentualny Linux po RTM — otwarte decyzje właściciela.
- Wersja źródłowa `1.0.0` pozostaje technicznym targetem RTM; nie zmieniać na `1.x` bez decyzji właściciela.
- `Build-RTM.ps1` i publikacja artefaktów nie są uruchamiane automatycznie przy zwykłych buildach.

## 15. Project-specific rules and approvals

- Standardowy build: `tools/Build-Local.ps1` (Windows); zwykłe buildy trafiają do `artifacts/build-<BuildID>/`, nie do `Releases/`.
- Każda kompilacja zużywa unikalny Build ID; nie wolno cofać/resetować licznika w `build-state.json`.
- Brak commit/tag/push/release bez akceptacji właściciela (zasada checkpoint-group z `Github.md`).
- Testy nie wykonują realnego zdalnego power off/reboot ani nie ruszają `%LOCALAPPDATA%\Wakebyte` użytkownika; używają fixture loopback i katalogów tymczasowych.
- Sekrety, klucze prywatne, certyfikaty podpisu i dane użytkownika nigdy nie trafiają do repo ani artefaktów.
- Zmiana platformy, zależności, modelu danych, formatu eksportu, UX przekraczającego ustalony zakres lub publikacja wymagają decyzji właściciela.
