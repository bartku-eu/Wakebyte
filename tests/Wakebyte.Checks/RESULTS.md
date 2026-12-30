# Wyniki weryfikacji — 25.10.2026

Wakebyte 1.0.0 RTM, Windows x64, .NET 10, Avalonia 12.1.4: 55 sprawdzeń zaliczonych w konfiguracji testowej Debug framework-dependent, kompilacja bez ostrzeżeń i błędów. Oba foldery produkcyjne Release (framework-dependent oraz self-contained) przeszły osobny test uruchomienia/renderowania i trzy cykle maksymalizacji/przywrócenia na Windows. Self-contained zawiera środowisko .NET i biblioteki natywne w EXE. Podpisy lokalnego EXE obu wariantów oraz DLL framework-dependent są poprawne.

- Wake-on-LAN: struktura magic packet i rzeczywisty odbiór datagramu UDP.
- Zapis: konfiguracja, kopie zapasowe, odzyskiwanie, zachowanie uszkodzonego oryginału i blokowanie niebezpiecznego zapisu.
- SSH: hasło, szyfrowany klucz, zaufanie do hosta przed uwierzytelnianiem, zmiana klucza, sudo stdin, własne komendy, błędy uprawnień/kod 127, rozłączenie, anulowanie i timeout.
- Windows Credential Manager: zapis, odczyt, usunięcie i izolacja zmienionego kontekstu hosta.
- UI: dodawanie, edycja, ikony, trwały zapis, anulowanie, test SSH i potwierdzanie hosta, ukrywanie przewijania.
- Siatka urządzeń: elastyczna szerokość, 4 i 5 kolumn na szerokim obszarze, zawijanie wierszy bez nakładania, wspólny wiersz statusu hosta i SSH pod nazwą.
- Okna i przewijanie: wspólna zielona ramka, zaokrąglone rogi z rzeczywistym klipowaniem, prostokątne okno po maksymalizacji oraz cienki pasek bez strzałek z działającym przeciąganiem uchwytu.
- Dotyk: przesuwanie własnej belki, zmiana rozmiaru narożnikiem, większe strefy dotyku/pióra i ograniczenia rozmiaru.
- Mały ekran: okna główne 1280×740, 853×500, 640×480 i 420×360 jednostek logicznych; widoczna belka i akcje. Małe okna edycji, ustawień i informacji mają przewijaną zawartość oraz dostępne przyciski.
- Motyw i język: trwały zapis, Ciemny/Jasny/System, przełączanie istniejących kontrolek PL/EN, wykrywanie dodanego języka, fallback i uszkodzone pliki.
- Tłumaczenia PL/EN: zgodność kluczy i znaczników formatu; brak brakujących odwołań w kodzie/XAML.

Próba startu i renderowania dotyczy rzeczywistego `Wakebyte.exe` z bibliotekami w `lib`. Lokalna aplikacja i jej DLL są podpisane istniejącym certyfikatem użytkownika. Podglądy nie korzystają z konfiguracji ani poświadczeń użytkownika.

SSH w testach korzysta wyłącznie z serwera 127.0.0.1, który rejestruje komendy i nigdy ich nie wykonuje. Nie wyłączano ani nie restartowano urządzeń. Raporty i klucze fixture są poza repozytorium, w `%LOCALAPPDATA%\Wakebyte-TestRuns`.

Ograniczenia: testy dotyku są symulowane przez Avalonia Headless; sterownik Surface, fizyczny dotyk, pióro, obrót ekranu, skala 150% i klawiatura ekranowa wymagają potwierdzenia na urządzeniu. Nie uruchamiano graficznej aplikacji na Fedorze/Debianie ani nie tworzono paczek Linux. Start self-contained sprawdzono na komputerze deweloperskim; nie wykonywano osobnej próby na czystym Windows bez zainstalowanego .NET.

Dodatkowe regresje: powtarzane przywracanie wymiarów i pozycji po maksymalizacji, wygląd otwartych list motywu/języka, przełączanie języka trwałego dziennika (nowe i starsze wpisy, parametry komunikatów oraz odzyskiwanie przy uszkodzonych metadanych). Próba startu programu na Windows obejmuje trzy cykle maksymalizacji i przywrócenia.

Filtry/liczniki: przełączanie wszystkich/dostępnych/niepotwierdzonych, zachowanie wyszukiwania, pojedyncze aktywne zaznaczenie i podświetlenie w ciemnym motywie. Geometria zawartości przycisków potwierdza wspólny środek ikony i napisu. Test klawiatury potwierdza Esc w ustawieniach i dzienniku oraz zamknięcie najpierw listy rozwijanej bez zapisu ustawień.

Nagłówek kafelka: nazwa i statusy są grupą po prawej stronie ikony, bez nakładania; adres i nazwa systemu są we wspólnym panelu zawijanym.

## 2026-12-25 — standard Release.md i funkcje 1.0 (Beta · Build 261225005)

- Nowy standard: Build ID `YYMMDDNNN` (`261225005`) przydzielony przez `tools/allocate_build_id.py`, stan w wersjonowanym `build-state.json`, `InformationalVersion` = `Beta Build 261225005`, `AssemblyVersion`/`FileVersion` = `1.0.0.0`, UI pokazuje `Beta · Build 261225005`.
- Pełne testy Debug framework-dependent: **71/71 checks passed** (wcześniejszy historyczny wynik 55 dotyczy poprzedniego pakietu RTM i pozostaje bez zmian powyżej). Testy objęły m.in. WOL, zapis/odzyskiwanie, SSH/host key/sudo, import/eksport i scalanie, sonda dual-address, fallback SSH, relay WOL i kod 127, skaner LAN, walidację oraz headless UI (edytor, menu, skaner, usuwanie relay, logowanie relay, małe okna).
- Standardowy folder Windows x64 Debug framework-dependent zbudowany przez `tools/build.sh`: `artifacts/build-261225005/` (EXE w root, `lib/`, `Lang/`, `LICENSES/`, `START.txt`; bez ZIP i bez folderu `Releases/`). Build przeprowadzono w kontenerze Linux jako cross-publish — **nie uruchomiono natywnie na Windows**.
- Zrzuty headless (Skia) odświeżone w `docs/Screenshots/`, w tym nowe widoki: menu akcji, edytor z serwerem pośrednim, skaner przed i po skanie, ustawienia z Build ID.
- Tłumaczenia: 83 nowe klucze w `localization/PL.json` i `localization/EN_US.json` z zachowaniem zgodności kluczy/placeholderów; opisane w `docs/TRANSLATIONS.md`.
- Właściciel potwierdził zadowalające wyniki wcześniejszych testów Windows i Surface Go 2 (2026-12-25); nowe funkcje (skan LAN, adres zapasowy/Tailscale, relay WOL, import/eksport) nadal wymagają ręcznego sprawdzenia na Windows 11 / Surface Go 2 przy 150% przed RTM.
- Ograniczenia: testy headless/uprządzeń symulowanych nie zastępują natywnego Windows, `arp.exe`, skanowania prawdziwej sieci LAN ani podpisu/startu EXE na Windows. Podpisywanie lokalne i `tools/Build-Local.ps1` wymagają maszyny Windows.

## 2026-12-25 — poprawki UI, Surface Pen, strony w głównym oknie (Beta · Build 261225016)

- **74/74 checks passed** w konfiguracji Debug framework-dependent; fixture loopback, brak realnych komend poweroff/reboot.
- Nagłówek: zamiast menu `⋯` trzy ikonowe akcje (Skanuj sieć, Importuj konfigurację, Eksportuj konfigurację) na lewo od „Dodaj komputer”; wspólne style, tooltipy i nazwy dostępności PL/EN, brak przycinania w 420 × 360.
- Kafelki urządzeń: edycja i usunięcie jako ikony w prawym górnym rogu; dolny rząd Testuj/Wyłącz/Restart/Wybudź wyrównany do prawej z „Wybudź” na końcu; zawijanie z zachowaniem wyrównania do prawej (`RightAlignedWrapPanel`); IP, MAC i system w jednym wierszu. Akcja „Usuń zapamiętane dane logowania” przeniesiona do okna edycji.
- Dziennik działań i Ustawienia otwierają się jako strony w głównym oknie zamiast osobnych okien; aktywna pozycja sidebara jest podświetlona, akcje nagłówka są widoczne tylko na stronie komputerów. Usunięto dekoracyjny panel „Sieć lokalna / Twój pulpit sterowania LAN”; na dole sidebara zostaje wersja/Build ID.
- Surface Pen: `BorderlessFrame` dopuszcza pióro bez wymogu `IsPrimary` (z blokadą prawego przycisku/erasera), używa tunelowych handlerów z `handledEventsToo`, capture na kontrolce i większej strefy chwytu pióra; testy obejmują reguły wskaźników, a pełne sprawdzenie fizycznym rysikiem na Surface Go 2 pozostaje do potwierdzenia przez właściciela.
- Zrzuty headless odświeżone w `docs/Screenshots/`: m.in. `main-minimum-pl.png`, `activity-dark-pl.png`, `settings-dark-pl.png` (strona w głównym oknie).
- Tłumaczenia: dodano klucz `testuj` (PL/EN) i opisano w `docs/TRANSLATIONS.md`; łącznie 84 nowe klucze względem poprzedniej wersji standardu.
- Standardowy artefakt `artifacts/build-261225016/` zbudowany przez `tools/build.sh` (Linux cross-publish Windows x64 Debug framework-dependent); nie uruchamiano natywnie na Windows.

## 2026-12-26 — wyszukiwanie zamiast zielonego panelu, warunkowy baner ostrzeżeń (Beta · Build 261226003)

- **75/75 checks passed** w konfiguracji Debug framework-dependent; fixture loopback, brak realnych komend poweroff/reboot.
- Usunięto statyczny zielony panel informacyjny ze strony komputerów; pole wyszukiwania `SearchBox` jest teraz na górze strony przed licznikami-filtrami, a `ResultLabel` bezpośrednio pod nim.
- `BannerText`/`StatusBanner` są domyślnie ukryte i pokazują się tylko warunkowo (nieczytelny dziennik, błąd odczytu/zapisu, odzyskiwanie danych); komunikaty aktualizują się po zmianie języka. Usunięto domyślny tekst „Sterowanie w sieci LAN…” z UI (klucz lokalizacji zachowany).
- Nowy test headless sprawdza położenie pola wyszukiwania nad licznikami w oknie 420 × 360, brak statycznego zielonego panelu na normalnym starcie oraz pojawienie się i tłumaczenie ostrzeżenia przy uszkodzonym `activity.json`.
- Zrzuty headless odświeżone w `docs/Screenshots/`; zaktualizowano opisy w `README.md`, `Project.md`, `docs/SCREENSHOTS.md` i `docs/handoff/*`.
- Standardowy artefakt `artifacts/build-261226003/` zbudowany przez `tools/build.sh` (Linux cross-publish Windows x64 Debug framework-dependent); nie uruchamiano natywnie na Windows.

## 2026-12-26 — responsywny pełny rząd akcji kafelka (Beta · Build 261226007)

- **75/75 checks passed** w konfiguracji Debug framework-dependent; fixture loopback, brak realnych komend poweroff/reboot.
- Dolny rząd kafelka to teraz cztery równe przyciski w siatce `*,8,*,8,*,8,*`, wypełniające całą szerokość od lewej do prawej: **Wybudź, Restart, Wyłącz, Testuj**; między sąsiednimi przyciskami są stałe odstępy 8 px (bez pustej przerwy przed Testuj).
- Zawartość przycisków jest w `Viewbox` ze `Stretch=Uniform` i `StretchDirection=DownOnly`, dzięki czemu przy węższym kafelku (także 420 × 360) ikona i etykieta skalują się bez przycinania, a cztery przyciski pozostają w jednym rzędzie. Usunięto nieużywany `RightAlignedWrapPanel`.
- Testy headless sprawdzają kolejność, równe szerokości, wypełnienie od 16 px od lewej do 16 px od prawej, odstępy 8 px, brak zawijania oraz brak przycinania zawartości w oknie 420 × 360.
- Zrzuty headless odświeżone w `docs/Screenshots/`; zaktualizowano `README.md`, `Project.md`, `docs/SCREENSHOTS.md` i `docs/handoff/*`.
- Standardowy artefakt `artifacts/build-261226007/` zbudowany przez `tools/build.sh` (Linux cross-publish Windows x64 Debug framework-dependent); nie uruchamiano natywnie na Windows.

## 2026-12-26 — UX i uproszczenie połączeń: trasa LAN/Tailscale, szablon relay, edytowalne polecenia SSH, powiadomienia (Beta · Build 261226024)

- **77/77 checks passed** w konfiguracji Debug framework-dependent; fixture loopback, brak realnych komend poweroff/reboot. Kompilacja testów i zrzuty użyły jawnie `/p:BuildId=261226024`, bez dodatkowego zużycia licznika.
- Status i trasa: po wczytaniu urządzenia pokazują `Sprawdzanie…` / `Sprawdzanie statusu…`; pierwsza sonda obu adresów startuje natychmiast, kolejne są okresowe. `ApplyProbe` ustawia aktywną trasę i plakietkę `LAN`/`TAILSCALE` przy adresie, MAC i systemie na kafelku; w modelu i UI działa priorytet LAN.
- Adresy: etykiety `Adres LAN` i `Adres Tailscale (opcjonalnie)`; usunięto osobne pole `SshHost` z edytora, zachowując legacy pole i kompatybilność odczytu/eksportu.
- Relay WOL: globalny domyślny szablon w Ustawieniach (`settings.json`) i nadpisanie per serwer w edytorze; domyślnie `wakeonlan -i {broadcast} -p {port} {mac}`, obsługiwane placeholdery `{mac}`, `{ip}`, `{broadcast}`, `{port}` (`{mac}` wymagany); poza LAN bez relay route resolver zwraca `Unavailable` i czytelny błąd.
- SSH: zawsze edytowalne pola polecenia wyłączenia i restartu, domyślnie Windows `shutdown.exe /s /t 0` / `/r /t 0`, Linux `sudo poweroff` / `sudo systemctl reboot`; wykonanie dokładnie jak wpisano, bez trybów sudo i hasła na stdin; walidacja jednoliniowa do 1024 znaków.
- Powiadomienia: usunięto górny panel operacji; `ToastStack`/`ToastHost` w głównym oknie i edytorze pokazuje postęp z czasem i anulowaniem oraz sukces (~4–5 s) i błąd (~10 s) z przyciskiem zamknięcia; szczegóły trafiają do dziennika. Potwierdzenia, logowanie SSH i zatwierdzanie klucza hosta pozostały modalne.
- Tłumaczenia PL/EN_US: dodano nowe klucze z zachowaniem zgodności kluczy i placeholderów, opisane w `docs/TRANSLATIONS.md`.
- Dokumentacja i zrzuty headless (Skia) odświeżone: `README.md`, `Project.md`, `TESTY-URZADZENIE.md`, `docs/SCREENSHOTS.md`, `docs/TRANSLATIONS.md`, `docs/handoff/*`, w tym nowy `docs/Screenshots/toast-dark-pl.png`.
- Standardowy artefakt `artifacts/build-261226024/` zbudowany przez `tools/build.sh` (Linux cross-publish Windows x64 Debug framework-dependent; `Wakebyte.exe`, `lib/`, `Lang/`, `LICENSES/`, `START.txt`; bez ZIP i `Releases/`). Nie uruchomiono natywnie na Windows; weryfikacja Windows 11 / Surface Go 2 150% pozostaje po stronie właściciela.

## 2026-12-29 — płaski artefakt bez `lib/` i kursor zmiany rozmiaru dla rysika (Beta · Build 261229007)

- **77/77 checks passed** w konfiguracji Debug framework-dependent na hoście Linux (Avalonia.Headless/Skia + fixture loopback Paramiko); brak realnych operacji power off/reboot. Kompilacja testów i zrzuty użyły `/p:BuildId=261229007`, bez dodatkowego zużycia licznika.
- Usunięto `tools/build-support/FolderLayout.targets` i import z `Wakebyte.csproj`; publikacja framework-dependent jest standardowa i płaska — `Wakebyte.exe`, `Wakebyte.dll`, `.deps.json`, `.runtimeconfig.json`, PDB i zależności leżą obok siebie, bez `lib/`.
- `Localizer` ładuje `Lang` wyłącznie z `Path.Combine(AppContext.BaseDirectory, "Lang")`; test sprawdza katalog domyślny tłumaczeń. Skrypty `build.sh`, `Build-Local.ps1`, `Build-RTM.ps1` walidują płaski układ i podpisują `Wakebyte.dll` w katalogu głównym.
- Dodano obsługę kursora zmiany rozmiaru przy hover rysika (`PointerType.Pen`) nad krawędzią i narożnikiem okna; testy sprawdzają mapowanie krawędzi na kursor i typy wskaźników.
- Standardowy artefakt `artifacts/build-261229007/` zbudowany przez `tools/build.sh` (Linux cross-publish Windows x64 Debug framework-dependent): `Wakebyte.exe`, `Wakebyte.dll`, `.deps.json`, `.runtimeconfig.json`, zależności, `Lang/`, `LICENSES/`, `START.txt`; brak `lib/`. Zaktualizowano dokumentację układu i zrzuty headless.
- Ograniczenie: artefakt nie został uruchomiony natywnie na Windows; start płaskiego folderu, lokalizacja z `BaseDirectory/Lang`, podpisy i hover rysika na Surface Go 2 pozostają do weryfikacji natywnej.

## 2026-12-29 — spójne promienie kontrolek 4/3/0 DIP (Beta · Build 261229009)

- **77/77 checks passed** (Debug, Linux headless/Skia + fixture loopback; brak realnych operacji power off/reboot).
- Ujednolicono promienie: okna i dialogi 0 DIP, karty/panele/przyciski/pola tekstowe/ComboBox/elementy list/ikonki 4 DIP, plakietki trasy 3 DIP; pasek przewijania bez zmian.
- Zaktualizowano `App.axaml`, `Themes/Selectors.axaml`, `MainWindow.axaml`, `Project.md`, testy oraz zrzuty headless.
- Nowy płaski artefakt `artifacts/build-261229009/` (`Wakebyte.exe`, `Wakebyte.dll`, `.deps.json`, `.runtimeconfig.json`, zależności, `Lang/`, `LICENSES/`, `START.txt`; bez `lib/`), zbudowany przez `tools/build.sh`. Weryfikacja natywna Windows i rysika Surface Go 2 pozostaje po stronie właściciela.

## 2026-12-30 — natywny rozszerzony obszar klienta jak w Noteix (Beta · Build 261230003)

- **77/77 checks passed** (Debug, Linux/Avalonia.Headless + fixture loopback; brak realnych operacji power off/reboot). Kompilacja testów i zrzuty użyły `/p:BuildId=261230003`.
- Usunięto własną ramkę `WindowFrame`, przezroczyste tło i clip narożników; okna używają `WindowDecorations="BorderOnly"` + `ExtendClientAreaToDecorationsHint` + `ExtendClientAreaTitleBarHeightHint=36` (Avalonia 12 nie ma już `ExtendClientAreaChromeHints`; odpowiednikiem jest `BorderOnly`), a `WindowBar` ma rolę `TitleBar` i pozostaje własną belką 36 DIP. Margines `WindowDecorationMargin` jest stosowany do treści.
- Na Windows 11 DWM ma rysować natywną ramkę, cień i zaokrąglone rogi; w headless okna pozostają prostokątne. Wymaga potwierdzenia na fizycznym Windows 11 / Surface Go 2 150%.
- Zaktualizowano `Project.md`, `docs/handoff/*`, `docs/SCREENSHOTS.md`, testy i zrzuty; nowy płaski artefakt `artifacts/build-261230003/` bez `lib/` zbudowany przez `tools/build.sh`. Rotacja usunęła `build-261229004`.

## 2026-12-30 — belka z marką, sidebar pod belką, slim ikony i naprawa przycisków okna (Beta · Build 261230005)

- **78/78 checks passed** (Debug, Linux headless/Skia + fixture loopback; brak realnych operacji power off/reboot).
- Logo i nazwa `wakebyte` są w belce aplikacji nad całą szerokością; sidebar znajduje się pod belką. W trybie slim ikony nawigacji są wycentrowane w przyciskach.
- Naprawiono hover i kliknięcia przycisków minimalizacji/maksymalizacji/zamknięcia: rola `TitleBar` obejmuje tylko tło belki, a przyciski są osobną warstwą nad nim. Dodano test hover i zamykania okna kliknięciem.
- Zaktualizowano `Project.md`, `docs/handoff/*`, zrzuty headless i testy. Nowy płaski artefakt `artifacts/build-261230005/` bez `lib/` zbudowany przez `tools/build.sh`. Weryfikacja natywna Windows/rysika pozostaje po stronie właściciela.

## 2026-12-30 — usunięta etykieta sidebara i niższe przyciski kafelków (Beta · Build 261230007)

- **78/78 checks passed** (Debug, Linux headless/Skia + fixture loopback; brak realnych operacji power off/reboot).
- Usunięto etykietę „Twoja przestrzeń” z sidebara; przyciski akcji kafelków (Wybudź/Restart/Wyłącz/Testuj) mają teraz stałą wysokość 36 DIP i padding 8/6 DIP, nadal w jednym równym rzędzie.
- Zaktualizowano testy, `Project.md`, zrzuty i płaski artefakt `artifacts/build-261230007/` zbudowany przez `tools/build.sh`; rotacja usunęła `build-261229009`.

## 2026-12-30 — faza RC: paczka Windows x64 framework-dependent i self-contained (RC · Build 261230008)

- **78/78 checks passed** (Debug, Linux/Avalonia.Headless + fixture loopback Paramiko; brak realnych operacji power off/reboot). Kompilacja testów, testy i zrzuty użyły `/p:BuildId=261230008 /p:Phase=RC`; Build ID w `build-state.json` ma fazę `RC`.
- Przygotowano paczkę RC w `Releases/Wakebyte-RC-261230008/`:
  - `Wakebyte-RC-261230008-win-x64-framework-dependent/` — płaski układ (`Wakebyte.exe`, `Wakebyte.dll`, `.deps.json`, `.runtimeconfig.json`, zależności, `Lang/`, `LICENSES/`, `START.txt`, `SHA256SUMS.txt`, bez `lib/`),
  - `Wakebyte-RC-261230008-win-x64-self-contained/` — pojedynczy `Wakebyte.exe` z osadzonym .NET 10, `Lang/`, `LICENSES/` (w tym notice'y .NET), `START.txt`, `SHA256SUMS.txt`.
- Paczkę zbudowano na hoście Linux przez `tools/build-rc.sh` (cross-publish). Jest **niepodpisana** i **nie wykonano na niej smoke testu Windows**; natywna weryfikacja Windows 11 / Surface Go 2 150% oraz podpis lokalny wymagają uruchomienia `tools/Build-RC.ps1` na Windows lub testu tej paczki przez właściciela.
- Zaktualizowano README/README.pl, Project.md, docs/handoff/*, docs/SCREENSHOTS.md i zrzuty (widoczny `RC · Build 261230008`). Dodano skrypty `tools/Build-RC.ps1` i `tools/build-rc.sh`; domyślna faza w skryptach i projekcie to `RC`.

## 2026-12-30 — sekcja O aplikacji: BARTKU.EU, bartku.eu, github.bartku.eu (RC · Build 261230009)

- **78/78 checks passed** (Debug, Linux headless/Skia + fixture loopback; brak realnych operacji power off/reboot). Kompilacja i testy użyły domyślnej fazy RC i Build ID `261230009`.
- Zaktualizowano sekcję O aplikacji w stronie Ustawienia oraz w osobnym oknie ustawień: `Developer: BARTKU.EU` / `Deweloper: BARTKU.EU`, strona `bartku.eu`, GitHub `github.bartku.eu`; nazwa „BARTKU DEV STUDIO” nie występuje. Inne social media pozostały nieaktywnymi placeholderami/nie są wyświetlane.
- Dodano klucze `deweloper`, `strona_internetowa`, `github` w PL/EN_US i opis w `docs/TRANSLATIONS.md`; zaktualizowano testy, `Project.md`, README i zrzuty.
- Nowa paczka RC: `Releases/Wakebyte-RC-261230009/` (framework-dependent + self-contained, SHA-256), zbudowana przez `tools/build-rc.sh`; poprzednia `261230008` pozostała bez zmian. Paczka jest niepodpisana (cross-publish Linux); smoke test Windows i podpis pozostają do wykonania na Windows.

## 2026-12-30 — panel O aplikacji wg Design §5.7 (RC · Build 261230013)

- **78/78 checks passed** (Debug, Linux headless/Skia + fixture loopback; brak realnych operacji power off/reboot).
- Dodano współdzielony `src/Wakebyte/AboutPanel.axaml(.cs)` używany w stronie Ustawienia (`MainWindow`) i w `SettingsWindow`: dwupanelowa karta 4 DIP z separatorem 1 DIP, poniżej 560 DIP układ pionowy z separatorem poziomym i paddingiem 16 DIP.
- Lewa część: logo 56/48 DIP, Wakebyte, opis, osobne pola Wersja (BuildInfo.VersionDisplay) i Build (BuildInfo.BuildId). Prawa: Twórca BARTKU.EU, klikalne linki https://bartku.eu i https://github.bartku.eu z ikoną, tooltipem i nazwą dostępności, nieaktywne Facebook/X z „wkrótce”/„Coming soon”, copyright. Runtime/język jako przyciszone informacje techniczne pod panelem.
- Dodano teksty PL/EN i opis w `docs/TRANSLATIONS.md`; zaktualizowano testy obu miejsc, responsywność, `Project.md`, `docs/SCREENSHOTS.md`, świeże zrzuty `docs/Screenshots/about-dark-pl.png` i `about-light-pl.png` oraz mockupy w `docs/mockups/`.
- Paczka RC `Releases/Wakebyte-RC-261230013/` (framework-dependent + self-contained, SHA-256) zbudowana przez `tools/build-rc.sh`; zgodnie z polityką retencji w `Releases/` pozostały trzy pakiety: `261230013` (aktualny) oraz dwa poprzednie `261230009` i `261230008`. Paczka jest niepodpisana (cross-publish Linux); smoke test Windows i podpis pozostają do wykonania na Windows.
