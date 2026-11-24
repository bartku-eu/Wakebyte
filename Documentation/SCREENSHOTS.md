# Zrzuty ekranu

Zrzuty przedstawiają rzeczywiste widoki aplikacji wyrenderowane przez Avalonię w trybie headless z użyciem Skia. Dane są demonstracyjne: żadna konfiguracja, dziennik ani poświadczenia użytkownika nie są odczytywane. Zrzuty nie zawierają prawdziwych adresów ani sekretów.

Wszystkie obrazy powstały przy skali 100% i bez dekoracji menedżera okien — widoczna jest własna belka Wakebyte. Kolory i układ odpowiadają motywowi ciemnemu lub jasnemu wybranemu w Ustawieniach.

## Okno główne

| Ciemny | Jasny |
|---|---|
| ![Okno główne w ciemnym motywie](Screenshots/main-dark-pl.png) | ![Okno główne w jasnym motywie](Screenshots/main-light-pl.png) |

Responsywna siatka kafelków, liczniki działające jako filtry, status hosta i SSH w jednej linii oraz wspólny pasek akcji. Na szerokim ekranie kafelki układają się w wiele kolumn.

### Szeroka siatka

![Szeroka siatka urządzeń](Screenshots/main-grid-dark-pl.png)

### Wąskie okno

![Wąskie okno z panelem nawigacji w postaci pasków](Screenshots/main-compact-pl.png)

Poniżej 900 jednostek szerokości panel nawigacji zwija się do ikon, akcje przechodzą do kolejnych wierszy, a zawartość pozostaje przewijalna. Minimalny rozmiar okna to 420 × 360 jednostek.

### Wersja angielska

![Okno główne w języku angielskim](Screenshots/main-dark-en.png)

## Edycja komputera

| Dane podstawowe i ikona | Połączenie SSH |
|---|---|
| ![Formularz edycji komputera](Screenshots/editor-dark-pl.png) | ![Sekcja połączenia SSH w formularzu](Screenshots/editor-ssh-dark-pl.png) |

Formularz waliduje adres, MAC, porty i profile systemu. Sekcja SSH pozwala wybrać hasło lub klucz, osobny host i port, użytkownika oraz tryb podniesienia uprawnień. Własne polecenia są opcjonalne i wysyłane dokładnie tak, jak je wpisano.

## Ustawienia

![Okno ustawień](Screenshots/settings-dark-pl.png)

Motyw i język są zapisywane lokalnie. Dodatkowe pliki tłumaczeń w `Lang` są wykrywane po ponownym otwarciu ustawień; szczegóły opisuje [TRANSLATIONS.md](TRANSLATIONS.md).

## Ponowne wygenerowanie

Zrzuty generuje `Tests/Screenshots.cs` w projekcie testowym, korzystając z `Avalonia.Headless` i renderowania Skia. Skrypt buduje projekt testowy w konfiguracji Debug i zapisuje obrazy do `Documentation/Screenshots`:

```powershell
.\scripts\Capture-Screenshots.ps1
```

Odpowiednik bez skryptu:

```powershell
dotnet build Tests/Wakebyte.Checks.csproj -c Debug --no-self-contained
dotnet Tests/bin/Debug/net10.0/Wakebyte.Checks.dll --screenshots Documentation/Screenshots --preview-screenshots --preview-grid
```

Przełącznik `--preview-screenshots` uruchamia wyłącznie wbudowane dane demonstracyjne okna głównego. Generator nie otwiera katalogu danych użytkownika i nie wykonuje żadnych operacji sieciowych ani zasilania.

Ograniczenia: renderowanie headless nie odtwarza efektów systemowego menedżera okien, animacji systemowych ani skalowania DPI innego niż 100%. Wygląd na Surface Go 2 i przy skali 150% nadal wymaga testu na urządzeniu zgodnie z [TESTY-URZADZENIE.md](../TESTY-URZADZENIE.md).
