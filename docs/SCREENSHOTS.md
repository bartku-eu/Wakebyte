# Zrzuty ekranu

Zrzuty przedstawiają rzeczywiste widoki aplikacji wyrenderowane przez Avalonię w trybie headless z użyciem Skia. Dane są demonstracyjne: żadna konfiguracja, dziennik ani poświadczenia użytkownika nie są odczytywane. Zrzuty nie zawierają prawdziwych adresów ani sekretów.

Wszystkie obrazy powstały przy skali 100% i bez kompozycji DWM — widoczna jest własna belka Wakebyte, a okna są prostokątne (natywne zaokrąglone rogi i cień rysuje DWM na Windows 11). Kolory i układ odpowiadają motywowi ciemnemu lub jasnemu wybranemu w Ustawieniach. W panelu i w Ustawieniach widać `RC · Build <BuildID>` (`YYMMDDNNN` z `build-state.json`). Na stronie komputerów nie ma statycznego zielonego banera — jest tam pole wyszukiwania.

## Okno główne

| Ciemny | Jasny |
|---|---|
| ![Okno główne w ciemnym motywie](Screenshots/main-dark-pl.png) | ![Okno główne w jasnym motywie](Screenshots/main-light-pl.png) |

Na górze strony komputerów jest pole wyszukiwania (w miejscu usuniętego zielonego panelu informacyjnego), pod nim liczniki działające jako filtry, responsywna siatka kafelków i wspólny pasek akcji; warunkowy panel ostrzeżeń pojawia się tylko przy problemach z danymi. Status hosta i SSH są w jednej linii. Po lewej stronie „Dodaj komputer” są trzy ikonowe akcje: skan sieci, import i eksport konfiguracji. Na kafelku adres IP, MAC, system i plakietka aktywnej trasy `LAN`/`TAILSCALE` są w jednym wierszu, edycja i usuwanie w prawym górnym rogu, a dolny rząd tworzą cztery równe, responsywne przyciski na całą szerokość: Wybudź, Restart, Wyłącz, Testuj (z jednakowymi odstępami 8 px). Sidebar na dole pokazuje tylko wersję/Build ID. Na szerokim ekranie kafelki układają się w wiele kolumn.

### Szeroka siatka

![Szeroka siatka urządzeń](Screenshots/main-grid-dark-pl.png)

### Minimalne okno

![Minimalne okno 420 × 360](Screenshots/main-minimum-pl.png)

### Wąskie okno

![Wąskie okno z panelem nawigacji w postaci pasków](Screenshots/main-compact-pl.png)

Poniżej 900 jednostek szerokości panel nawigacji zwija się do ikon, akcje przechodzą do kolejnych wierszy, a zawartość pozostaje przewijalna. Minimalny rozmiar okna to 420 × 360 jednostek; docelowo Windows 11 desktop i Surface Go 2 przy 150%. Na wąskim kafelku cztery przyciski nadal wypełniają cały dolny rząd w jednej linii, a ich zawartość skaluje się bez przycinania.

### Wersja angielska

![Okno główne w języku angielskim](Screenshots/main-dark-en.png)

## Edycja komputera

| Dane podstawowe i ikona | Serwer pośredni WOL i SSH |
|---|---|
| ![Formularz edycji komputera](Screenshots/editor-dark-pl.png) | ![Sekcja serwera pośredniego WOL](Screenshots/editor-relay-dark-pl.png) |

| Połączenie SSH, polecenia zasilania i test |
|---|
| ![Sekcja połączenia SSH i poleceń w formularzu](Screenshots/editor-ssh-dark-pl.png) |

Formularz waliduje `Adres LAN`, opcjonalny `Adres Tailscale`, MAC, porty i profile systemu. Sekcja Wake-on-LAN pozwala wybrać inny zapisany komputer jako serwer pośredni oraz edytować szablon domyślnie dziedziczony z Ustawień (`wakeonlan -i {broadcast} -p {port} {mac}`) z placeholderami `{mac}`, `{ip}`, `{broadcast}`, `{port}`. Sekcja SSH pozwala wybrać hasło lub klucz, port i użytkownika. Pola „Polecenie wyłączenia” i „Polecenie restartu” są zawsze widoczne; domyślnie Windows ma `shutdown.exe /s /t 0` i `shutdown.exe /r /t 0`, a Linux `sudo poweroff` i `sudo systemctl reboot`. Polecenia są wykonywane dokładnie tak, jak je wpisano, bez trybów sudo i hasła na stdin.

## Skanowanie sieci LAN

| Przed skanowaniem | Wyniki skanu |
|---|---|
| ![Okno skanowania sieci LAN](Screenshots/scan-dark-pl.png) | ![Wyniki skanowania z urządzeniami i statusami](Screenshots/scan-results-dark-pl.png) |

Skaner wykrywa wyłącznie prywatne podsieci IPv4 w zakresie Windows x64 (bez admina i surowych gniazd), ogranicza podsieć do `/24` i 254 adresów, pokazuje postęp i anulowanie. Wyniki zawierają IP, MAC i nazwę hosta; urządzenia już na liście są oznaczone jako „Już na liście”, a „Dodaj zaznaczone” dodaje wybrane pozycje z wybranym systemem.

## Dziennik działań i Ustawienia w oknie głównym

Dziennik działań i Ustawienia nie otwierają już osobnych okien — są stronami w głównym oknie, wybieranymi z sidebara; zastępują widok komputerów, a wybrana pozycja jest podświetlona. Akcje nagłówka są widoczne tylko na stronie komputerów.

| Dziennik działań | Ustawienia |
|---|---|
| ![Dziennik działań w głównym oknie](Screenshots/activity-dark-pl.png) | ![Ustawienia w głównym oknie](Screenshots/settings-dark-pl.png) |

Dziennik pokazuje przewijalną listę wpisów (data, urządzenie, akcja, wynik) i odświeża się po nowych operacjach. W Ustawieniach motyw, język i globalny „Domyślny szablon polecenia relay WOL” zapisuje się przyciskiem „Zapisz”. Sekcja O aplikacji używa wspólnego panelu `AboutPanel`: po lewej logo, nazwa, opis oraz osobne pola Wersja i Build, po prawej twórca BARTKU.EU z linkami strona/GitHub oraz nieaktywnymi Facebook/X (`wkrótce`), a pod panelem przyciszone informacje techniczne. Poniżej 560 DIP panel układa się pionowo. Dodatkowe pliki tłumaczeń w `Lang` są wykrywane po ponownym otwarciu ustawień; szczegóły opisuje [TRANSLATIONS.md](TRANSLATIONS.md).

| Panel O aplikacji — ciemny | Panel O aplikacji — jasny |
|---|---|
| ![Panel O aplikacji w ciemnym motywie](Screenshots/about-dark-pl.png) | ![Panel O aplikacji w jasnym motywie](Screenshots/about-light-pl.png) |

### Pływające powiadomienia

![Pływające powiadomienia sukcesu i błędu](Screenshots/toast-dark-pl.png)

Górny panel operacji i informacyjne `Dialogs.Info` zostały zastąpione nakładką `ToastStack` w prawym dolnym rogu. Sukces znika automatycznie po około 4–5 s, błąd po około 10 s i ma przycisk zamknięcia; operacja w toku pokazuje czas i przycisk anulowania. Pełne szczegóły pozostają w dzienniku działań, a potwierdzenia, logowanie SSH i zatwierdzanie klucza hosta nadal są modalne.

## Ponowne wygenerowanie

Zrzuty generuje `tests/Wakebyte.Checks/Screenshots.cs` w projekcie testowym, korzystając z `Avalonia.Headless` i renderowania Skia. Skrypt buduje projekt testowy w konfiguracji Debug i zapisuje obrazy do `docs/Screenshots`:

```powershell
.\tools\Capture-Screenshots.ps1
```

Odpowiednik bez skryptu:

```powershell
dotnet build tests/Wakebyte.Checks/Wakebyte.Checks.csproj -c Debug --no-self-contained
dotnet tests/Wakebyte.Checks/bin/Debug/net10.0/Wakebyte.Checks.dll --screenshots docs/Screenshots --preview-screenshots --preview-grid
```

Przełącznik `--preview-screenshots` uruchamia wyłącznie wbudowane dane demonstracyjne okna głównego, stron dziennika/ustawień, edytora, powiadomień i skanera. Generator nie otwiera katalogu danych użytkownika i nie wykonuje żadnych operacji sieciowych ani zasilania (skaner używa wstrzykniętego fixture'u).

Ograniczenia: renderowanie headless nie odtwarza efektów systemowego menedżera okien, animacji systemowych ani skalowania DPI innego niż 100%. Wygląd na Windows 11, Surface Go 2 i przy skali 150% nadal wymaga testu na urządzeniu zgodnie z [TESTY-URZADZENIE.md](../TESTY-URZADZENIE.md).
