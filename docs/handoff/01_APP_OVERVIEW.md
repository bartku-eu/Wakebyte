# Wakebyte — przegląd aplikacji

## Cel i stan

Wakebyte jest desktopowym klientem LAN dla Windows do zarządzania zapisanymi komputerami. Obsługuje Wake-on-LAN (bezpośrednio i przez serwer pośredni SSH), sondę ICMP/TCP na dwóch adresach, test SSH, zdalne wyłączenie i restart. Akcje zasilania są wykonywane tylko na żądanie użytkownika.

Bieżąca faza: **RC**. Każda kompilacja otrzymuje unikalny **Build ID** `YYMMDDNNN` przydzielany przez `tools/allocate_build_id.py` i zapisywany w wersjonowanym `build-state.json`; w UI widać `RC · Build <ID>`. `Version`/`AssemblyVersion`/`FileVersion` pozostają techniczne `1.0.0`/`1.0.0.0`; pierwszy RTM to `1.0.0` (do zatwierdzenia). Główny cel: **Windows 11 x64** — desktop i **Surface Go 2 przy skalowaniu 150%**. Linux jest odłożony na przyszłość (możliwy update po RTM).

W kodzie działają: lista/edycja/usuwanie urządzeń, WOL bezpośredni i przez relay, adres LAN + opcjonalny Tailscale z priorytetem LAN, natychmiastowa sonda startowa (`Sprawdzanie…`) i okresowa, plakietka trasy `LAN`/`TAILSCALE`, globalny domyślny szablon relay w Ustawieniach i nadpisanie per serwer (`{mac}`, `{ip}`, `{broadcast}`, `{port}`), probe ICMP/TCP i SSH, hasło/klucz SSH, zaufanie host key per endpoint, zawsze edytowalne polecenia wyłączenia/restartu wykonywane dokładnie jak wpisano (bez trybów sudo i hasła na stdin), pływające powiadomienia z czasem/anulowaniem i automatycznym zamykaniem, bezpieczny magazyn poświadczeń, dziennik do 500 wpisów z tłumaczeniem, motyw Dark/Light/System, PL/EN_US/System i dodatkowe JSON-y językowe, import/eksport konfiguracji bez sekretów, skaner prywatnej sieci LAN na Windows, responsywne karty (edycja/usuwanie w prawym górnym rogu, dolne cztery równe przyciski na całą szerokość: Wybudź/Restart/Wyłącz/Testuj), trzy ikony skan/import/eksport obok „Dodaj komputer”, pole wyszukiwania na górze strony komputerów (zamiast statycznego zielonego panelu; ostrzeżenia pokazują się warunkowo), Dziennik działań i Ustawienia jako strony w głównym oknie, własna belka okna, obsługa myszy/dotyku/pióra (także Surface Pen), znikające paski przewijania, Escape dla dialogów i informacje o Build ID.

Automatyczne testy używają tylko loopback SSH fixture i nie wykonują realnego poweroff/reboot; skaner LAN jest testowany parserami i symulacją, a nie realnym `arp.exe`. Testy dotyku są headless; fizyczny Surface Go 2, DPI 150%, pióro, obrót i klawiatura ekranowa wymagają testu ręcznego właściciela. Wcześniejsze wyniki testów Windows i Surface Go 2 zostały potwierdzone przez właściciela jako zadowalające (2026-12-25); aktualne funkcje (m.in. trasa LAN/Tailscale, relay WOL, powiadomienia, uproszczone polecenia SSH) wymagają ręcznego sprawdzenia na Windows 11 i Surface Go 2 150%.

## Stos i konfiguracja

- C#/.NET 10 (`net10.0`), Avalonia 12.1.4 (`Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`), SSH.NET 2026.0.0.
- Testy: `tests/Wakebyte.Checks/Wakebyte.Checks.csproj`, fixture Paramiko `tests/Wakebyte.Checks/ssh_fixture.py`, zależności `tests/Wakebyte.Checks/requirements.txt`.
- Windows framework-dependent wymaga `Microsoft.NETCore.App` .NET Runtime 10 x64; self-contained zawiera runtime.
- `WAKEBYTE_SIGNING_THUMBPRINT` wybiera lokalny certyfikat podpisu w Windows Certificate Store. Nie przechowywać sekretów w repo.
- Dane: Windows `%LOCALAPPDATA%\Wakebyte`, Linux `LocalApplicationData`: `computers.json`, `known-hosts.json`, `activity.json`, `settings.json` (motyw, język, domyślny szablon relay) i `.bak` (Linux odłożony).
- Standardowy build: `tools/Build-Local.ps1` → `artifacts/build-<BuildID>/` (Debug, Windows x64, framework-dependent, płaski układ: EXE, DLL i zależności obok siebie, `Lang`/`LICENSES`); na Linux/cross `tools/build.sh`. Paczka RC: `tools/Build-RC.ps1` / `tools/build-rc.sh` → `Releases/Wakebyte-RC-<BuildID>/` (framework-dependent i self-contained, SHA-256). RTM na wyraźne zamówienie: `tools/Build-RTM.ps1` → `artifacts/RTM-<version>/` (dwa warianty, bez ZIP).

## Struktura

| Ścieżka | Rola |
|---|---|
| `src/Wakebyte/Wakebyte.csproj`, `BuildInfo.cs` | target, wersja techniczna, Build ID, zależności, metadane buildu |
| `src/Wakebyte/Program.cs`, `App.axaml(.cs)` | start Avalonia, mutex, preview |
| `src/Wakebyte/MainWindow*`, `ComputerEditor*`, `ScanWindow*`, `Computer.cs`, `DeviceGridPanel.cs`, `DeviceIcon.cs` | główny UI, formularz, skaner, model, siatka, ikony |
| `src/Wakebyte/BorderlessFrame.cs`, `WindowBar*`, `QuietScrolling.cs` | natywny extended client area (DWM), belka, maximize/restore, touch/pen, scrollbar |
| `src/Wakebyte/Services/` | DataStore, walidacja, WOL/probe, relay/route resolver, skaner, transfer, SSH, host keys, vault, settings |
| `src/Wakebyte/Localization/` | Localizer/lokalizacja logów |
| `src/Wakebyte/Themes/` | palety i selektory motywu |
| `localization/` | źródła `PL.json`, `EN_US.json` (kopia runtime w `Lang/`) |
| `tests/Wakebyte.Checks/` | fixture Paramiko, testy usług, headless UI i zrzuty |
| `tools/`, `tools/build-support/` | budowanie, przydział Build ID, rotacja, test, podpis, licencje, sync, zrzuty |
| `docs/`, `docs/handoff/` | dokumentacja użytkowa, techniczna i płaskie przekazanie |
| `assets/icons/` | logo/ikony aplikacji |
| `artifacts/` | ignorowane standardowe buildy i lokalne RTM |
| `build-state.json` | wersjonowany stan licznika Build ID |
