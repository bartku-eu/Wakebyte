# Wakebyte — historia uwag użytkownika

## Wymagania produktu

- Klient LAN dla systemów Windows/Linux, z głównymi akcjami WOL, power off i reboot przez SSH. Zakres 1.0 skierowany na **Windows 11 x64** (desktop + Surface Go 2 przy 150%); Linux odłożony na przyszłość, możliwy jako update po RTM.
- W czasie rozwoju build framework-dependent; przy wydaniu także self-contained (na wyraźne zamówienie). Paczki Linux nie są zamawiane.
- Użytkownik oczekuje działania i gotowego artefaktu, ale przy lokalnej prośbie nie chce nieuzgodnionego commita, pusha ani release; standard `Release.md` wprowadza Build ID `YYMMDDNNN`, `build-state.json` i standardowe `artifacts/build-<BuildID>/` zamiast folderu `Releases/`.
- Nowe wymagania zaakceptowane w planach 2026-12-19/20: eksport/import konfiguracji bez sekretów, skaner prywatnej sieci LAN (Windows x64, bez admina), podwójny adres LAN/Tailscale z priorytetem LAN i relay WOL przez SSH (`wakeonlan -i {broadcast} -p {port} {mac}`).

## Preferencje UI

- Ciemny/jasny/system, zielony akcent, cienka obramowana ramka, zaokrąglone rogi i własna belka.
- Ikony i tekst w przyciskach muszą być wycentrowane; zamykanie ma czerwony akcent.
- Kafelki mają tworzyć responsywną siatkę; nazwa i statusy są po prawej stronie ikony, system obok IP.
- Statusy mają być tekstem, np. `Niepotwierdzony | SSH: brak odpowiedzi`, bez ciężkiego tła.
- Liczniki na górze filtrują widok i zastępują dolne przyciski.
- Scrollbar ma być cienki i widoczny tylko podczas przewijania.
- Escape zamyka dziennik/ustawienia; pierwszy Escape zamyka otwartą listę.
- Surface Go 2 wymaga touch/pen drag/resize i poprawnego układu przy skali 150%.
- Listy języka/motywu muszą stylistycznie pasować do aplikacji.

## Problemy wcześniej korygowane

- Maximize/restore tracił poprzedni rozmiar; logikę scentralizowano w `BorderlessFrame` i objęto testem.
- Belka miała szary pasek i nierówne ikony; dodano własny chrom i stany kolorystyczne.
- SSH status był w złym miejscu; przeniesiono go pod nazwę urządzenia.
- System był samotnym tekstem przy krawędzi; przeniesiono go obok IP z zawijaniem.
- Dziennik pozostawał po polsku po zmianie języka; dodano katalog tłumaczeń logów.
- Linuxowe polecenia wymagały obsługi `sudo poweroff`/`sudo reboot` oraz `sudo -S -p ''`; custom command jest wysyłane dokładnie jak wpisane (ścieżki Linux odłożone w 1.0).
- Kod 127 zwykle oznacza niezgodny profil/polecenie (lub brak `wakeonlan` na relay), nie błąd UI.
- Migracja standardu: poprawiono nieaktualne ścieżki `Tests/`, `scripts/`, `Documentation/`, `Lang/` jako źródło; spłaszczono `docs/handoff/handoff` do `docs/handoff`; usunięto stary folder `Releases/`.
- Nowe uwagi UI 2026-12-25: trzy ikony (skan/import/eksport) zamiast menu `⋯`; naprawa przenoszenia i zmiany rozmiaru Surface Pen; Dziennik działań i Ustawienia jako strony w głównym oknie zamiast nowych okien; usunięcie dekoracyjnego panelu „Sieć lokalna / Twój pulpit sterowania LAN” z sidebara; na kafelkach Edytuj/Usuń w prawym górnym rogu, dolne akcje Testuj/Wyłącz/Restart/Wybudź wyrównane do prawej z „Wybudź” na końcu, a IP/MAC/system w jednym wierszu; „Usuń zapamiętane dane logowania” przeniesione do edycji.

## Styl współpracy

Komunikacja ma być konkretna, po polsku, z dokładną ścieżką i wynikiem testu. Rozdzielaj „sprawdzone lokalnie”, „headless” i „wymaga urządzenia”. Używaj `[DO WERYFIKACJI]` zamiast zgadywania. Nie usuwaj ani nie przepisuj plików bez przyczyny.

- 2026-12-26: usunięto statyczny zielony panel informacyjny na stronie komputerów i przeniesiono w jego miejsce pole wyszukiwania (nad licznikami); ostrzeżenia/błędy mają być pokazywane tylko warunkowo.
- 2026-12-26: dolny rząd kafelka ma mieć cztery równe, responsywne przyciski zajmujące całą szerokość od lewej do prawej w kolejności Wybudź, Restart, Wyłącz, Testuj — bez pustej przerwy między Wyłącz a Testuj.

- 2026-12-26: uproszczenie UX i połączeń: plakietka trasy `LAN`/`TAILSCALE` przy adresie/MAC/systemie, stan `Sprawdzanie…` i natychmiastowa sonda startowa, pola `Adres LAN` i `Adres Tailscale (opcjonalnie)` bez osobnego `SshHost`, globalny domyślny szablon relay w Ustawieniach + nadpisanie per serwer z placeholderem `{ip}`, zawsze widoczne i edytowalne polecenia wyłączenia/restartu wykonywane dokładnie jak wpisano (koniec z trybami sudo i hasłem na stdin), pływające powiadomienia zamiast górnego panelu operacji i informacyjnych okien.
- 2026-12-29: usunięto niestandardowy układ `lib/` i ręczne łączenie apphosta z `lib/Wakebyte.dll`; framework-dependent publikuje płasko (EXE, DLL i zależności obok siebie), a `Lang` jest ładowany wyłącznie z `BaseDirectory/Lang`. Dodatkowo hover rysika nad krawędzią/narożnikiem okna pokazuje kursor zmiany rozmiaru.
- 2026-12-29: ujednolicono promienie kontrolek do 4 DIP (plakietki 3 DIP, okna 0 DIP), aby pola tekstowe, dropdowny i przyciski nie były zbyt zaokrąglone względem kart i okien.
- 2026-12-30: okna przełączono na natywny rozszerzony obszar klienta jak w Noteix (`ExtendClientAreaToDecorationsHint`, `NoChrome`); usunięto przezroczyste tło, własną ramkę `WindowFrame` i clip rogów. Na Windows 11 rogi i cień rysuje DWM, w headless okna są prostokątne.
- 2026-12-30: logo i nazwa przeniesione do belki aplikacji nad całą szerokością; sidebar znajduje się pod belką, a w trybie slim ikony nawigacji są wycentrowane. Naprawiono kliknięcia i hover przycisków minimalizacji/maksymalizacji/zamknięcia (rola `TitleBar` tylko na tle belki, nie na przyciskach).
- 2026-12-30: usunięto zbędną etykietę „Twoja przestrzeń” z sidebara; przyciski akcji na kartach hostów zmniejszono do 36 DIP wysokości.
- 2026-12-30: zaktualizowano sekcję O aplikacji: deweloper BARTKU.EU (rezygnacja z BARTKU DEV STUDIO), strona bartku.eu, GitHub github.bartku.eu; inne social media pozostają placeholderami/nie są wyświetlane.
- 2026-12-30: panel O aplikacji przeprojektowany zgodnie z Design §5.7 i mockupem: wspólny `AboutPanel`, dwupanelowa karta 4 DIP z separatorem, osobne Wersja/Build, aktywny link bartku.eu/GitHub z ikoną/tooltipem/nazwą dostępności, nieaktywne Facebook/X „wkrótce”, copyright i techniczne informacje pod panelem; responsywny układ pionowy poniżej 560 DIP.
