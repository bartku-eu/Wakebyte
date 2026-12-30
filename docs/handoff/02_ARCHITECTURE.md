# Wakebyte — architektura i decyzje

## Przepływ danych

`Program` tworzy mutex i uruchamia `App`/`MainWindow`. MainWindow ładuje listę przez `DataStore` (walidacja `DeviceValidation.ValidateList`); `NetworkProbe` aktualizuje ping/TCP/SSH dla obu adresów. `ComputerEditor` waliduje przez `DeviceValidation` i zapisuje atomowo. Akcja użytkownika przechodzi przez `SshWorkflow` → `CredentialVault`/`KnownHosts` → `SshService`. Komendę tworzy `RemoteCommands`, a wynik trafia do `ActivityLog` i właściwości UI modelu `Computer`.

WOL: `WakeRouteResolver` wybiera trasę automatycznie na podstawie lokalnych podsieci. Lokalna prywatna podsieć (host lub broadcast) → `WakeOnLan.SendAsync` (magic packet UDP); poza podsiecią przy skonfigurowanym relay lub błąd sieciowy → `WakeViaRelayAsync`: logowanie SSH do hosta relay (własne dane/fallback/host key) i wykonanie rozwiniętego `RelayCommandResolver` (domyślnie `wakeonlan -i {broadcast} -p {port} {mac}`, dostępne `{mac}`, `{ip}`, `{broadcast}`, `{port}`). Poza LAN bez relay → `WakeRoute.Unavailable` i czytelny błąd. Po akcjach status jest obserwowany; zerwanie SSH przy shutdown/reboot jest niepotwierdzone, nie sukcesem.

Status/UI: po wczytaniu urządzenia mają `IsChecking = true` (`Sprawdzanie…`), a `MonitorAsync` uruchamia pierwszą sondę od razu i powtarza ją okresowo. `ApplyProbe` ustawia `Availability`, `SshAvailable`, `ResolvedHost`/`ResolvedSshHost` i `ActiveRoute` (`Lan`/`Fallback`), co daje plakietkę `LAN`/`TAILSCALE`. Operacje i komunikaty używają `ToastStack` (`ShowToast`, `ShowBusyToast` z czasem i anulowaniem); potwierdzenia, logowanie i klucz hosta pozostają w `Dialogs`.

Import/eksport: `DeviceTransferService` czyta/zapisuje `wakebyte.devices` v1 atomowo, waliduje limity (10 MB, 2000 urządzeń), scala po `Id`, pomija duplikaty MAC/host i czyści nieistniejące `RelayHostId`. Skan LAN: `NetworkScanner` + `LocalNetworks` (prywatne IPv4, limit `/24`/254) wykonuje ping równolegle i odczytuje `arp.exe -a` na Windows; `ScanWindow` pokazuje wyniki i zwraca wybrane do `MainWindow`.

## Warstwy

- Model/UI: `Computer` (w tym `FallbackHost`, `RelayHostId`, `RelayCommand`, `PowerOffCommand`, `RebootCommand`, runtime `[JsonIgnore]` w tym `IsChecking`/`ActiveRouteTag`), `Reachability`, XAML i code-behind. `MainWindow` przełącza strony komputerów/dziennika/ustawień; dolny rząd akcji kafelka używa siatki `*,8,*,8,*,8,*` i `Viewbox` DownOnly do responsywnego skalowania zawartości; `BorderlessFrame` nie rysuje już własnej ramki ani clipu: okna używają natywnego rozszerzonego obszaru klienta (`ExtendClientAreaToDecorationsHint`, `NoChrome`, tytuł 36 DIP), dzięki czemu DWM na Windows 11 zapewnia ramkę, cień i zaokrąglone rogi; `BorderlessFrame` obsługuje mysz, dotyk i rysik Surface Pen (pen bez wymogu `IsPrimary`, capture pointera, handler tunelowy `handledEventsToo`, kursor zmiany rozmiaru także przy hover rysika nad krawędzią/narożnikiem) oraz `OffScreenMargin`.
- Persistence: `DataStore`, JSON, plik tymczasowy, backup `.bak` i fail-closed recovery; `DeviceTransferService`.
- Network: `WakeOnLan`, `LocalNetworks`, `WakeRouteResolver`, `NetworkProbe`, `NetworkScanner`, `DeviceValidation`.
- Remote: `SshService`, `SshWorkflow`, `RelayCommandResolver`, `RemoteCommands`, `KnownHosts`.
- Secrets: Windows Credential Manager przez P/Invoke; Linux `/usr/bin/secret-tool` (odłożone).
- Localization/settings: `Localizer`, `LogTranslationCatalog`, `SettingsService`.

## Decyzje i konwencje

- `Computer.Id` jest stabilny i nie wolno go regenerować przy edycji/importze.
- Profile to wartości domenowe: system `Windows`/`Fedora`/`Debian`/`Inny Linux`; auth `Hasło`/`Klucz SSH`. Dawne pola `Elevation`, `UseCustomCommands`, `CustomSudoPassword`, `SshHost` są zachowane w JSON dla kompatybilności, ale bez bieżącego UI/użycia (poza legacy `SshHost` w rozwiązywaniu endpointu).
- Wszystkie teksty UI są w `localization/*.json` (runtime `Lang/*.json`); C# używa `L.T`/`L.F`, XAML `{loc:Tr}`. Klucze i placeholdery muszą być zgodne PL/EN_US.
- Build ID `YYMMDDNNN` jest w `AssemblyInformationalVersion` (`<Phase> Build <ID>`) i `BuildInfo.Display`; `AssemblyVersion`/`FileVersion` to `1.0.0.0`. Stan w `build-state.json`.
- Host key jest endpoint-specific (`[host]:port` faktycznie użytego adresu) i zapisywany dopiero po jawnej akceptacji; fallback wymaga osobnego zaufania. Kontekst vaultu pozostaje powiązany z głównym adresem/konfiguracją.
- SSH fallback następuje tylko po błędzie połączenia; błąd auth lub host key nie przełącza automatycznie.
- Hasła nie trafiają do JSON; Wakebyte nie zbiera ani nie przesyła hasła sudo. Polecenia zasilania i relay są wykonywane dokładnie jak wpisano (wymagane NOPASSWD lub komenda bez sudo).
- Operacje asynchroniczne mają CancellationToken, timeout i stan `IsBusy`.
- Custom title bar ma większe hit-testy dla touch/pen; popup ComboBox wymaga zasobów Fluent w `App.axaml`.

## Pułapki

- Broadcast musi odpowiadać podsieci; końcówka `.255` nie jest uniwersalna.
- Ping może być blokowany; host i SSH są raportowane osobno. Legacy `SshHost` nadal wpływa na `EffectiveSshHost`/endpoint, ale nie ma osobnego pola w UI.
- `RemoteCommands` zwraca zawsze skonfigurowane polecenie (lub domyślne `shutdown.exe /s|/r /t 0` dla Windows i `sudo poweroff` / `sudo systemctl reboot` dla Linuksa); jest ono jednoliniowe bez znaków kontrolnych, do 1024 znaków, bez automatycznego sudo i bez stdin. Globalny domyślny szablon relay jest w `settings.json` (`UserSettings.RelayCommand`), a per serwer w `Computer.RelayCommand`.
- Relay: walidacja odrzuca self-reference, cykle i host bez `SshEnabled`; kod 127 oznacza brak `wakeonlan` na relay.
- Import z brakującym relay czyści powiązanie i raportuje to w podsumowaniu; duplikaty MAC/host są pomijane.
- Skaner działa tylko na Windows x64 bez admina i tylko dla prywatnych IPv4; `arp.exe` uruchamiany przez `Process` z `CreateNoWindow`, bez powłoki.
- Nowe komunikaty logu trzeba rejestrować, inaczej stare wpisy mogą zostać w języku źródłowym.
- `WakeRouteResolver` dla urządzenia bez relay i znanego adresu poza lokalną podsiecią zwraca `Unavailable`; nie należy wtedy udawać bezpośredniej wysyłki.
- Po uszkodzeniu obu kopii `DataStore` nie nadpisuje danych automatycznie.
- `Copy-Licenses.ps1` czyta `src/Wakebyte/obj/project.assets.json` po restore/publish.
- Publikacja framework-dependent jest płaska: `Wakebyte.exe`, `Wakebyte.dll`, pliki `.deps.json`/`.runtimeconfig.json` i zależności leżą obok siebie; nie ma `lib/`. `Localizer` ładuje `Lang` z `AppContext.BaseDirectory/Lang`, bez fallbacku `../Lang`. Po zmianie publikacji trzeba uruchomić EXE na Windows.
- Certyfikat lokalny nie jest dostępny na CI. [DO WERYFIKACJI] Zaufanie podpisu na komputerach docelowych.
