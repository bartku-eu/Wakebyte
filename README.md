# Wakebyte

Klient LAN w C# / .NET 10 z Avalonia UI 12.1.4 i SSH.NET 2026.0.0. Wake-on-LAN, wyłączanie i restart przez SSH, własne polecenia, hasło lub klucz SSH, zapis urządzeń i dziennik działań.

## Bieżąca wersja

1.0.0 RTM. Numer wersji i unikalny identyfikator buildu są widoczne w Ustawieniach; wersja jest także w bocznym panelu szerokiego okna. Motyw: Ciemny / Jasny / System. Język: Polski / English / System, z wykrywaniem dodatkowych plików tłumaczeń.

Interfejs przełącza na wąski pasek nawigacji poniżej 900 jednostek szerokości, układa akcje w kolejnych wierszach i przewija zawartość. Minimalne główne okno to 420 × 360 jednostek; wszystkie okna dopasowują się do dostępnego obszaru ekranu i skali systemu. Kafelki urządzeń tworzą elastyczną siatkę (minimalna szerokość 400 jednostek, odstęp 12); na szerokim ekranie mieszczą się 4, 5 lub więcej kolumn. Nazwa i wspólny wiersz statusu hosta/SSH tworzą dwie linie po prawej stronie ikony, bez tła. System jest delikatnym dopiskiem obok adresu IP; na wąskim kafelku przechodzi do kolejnej linii. Liczniki na górze działają jako filtry; aktywny ma zieloną ramkę. Okna mają zieloną ramkę i zaokrąglone rogi, a przewijanie korzysta z cienkiego, zanikającego uchwytu bez strzałek. Przesuwanie belką oraz zmiana rozmiaru krawędziami i dolnym prawym uchwytem obsługują mysz, dotyk i pióro.

## Zrzuty ekranu

| Okno główne — ciemny | Okno główne — jasny |
|:--:|:--:|
| <img src="Documentation/Screenshots/main-dark-pl.png" width="480" alt="Okno główne w ciemnym motywie"> | <img src="Documentation/Screenshots/main-light-pl.png" width="480" alt="Okno główne w jasnym motywie"> |

| Edycja komputera | Ustawienia |
|:--:|:--:|
| <img src="Documentation/Screenshots/editor-dark-pl.png" width="480" alt="Formularz edycji komputera"> | <img src="Documentation/Screenshots/settings-dark-pl.png" width="480" alt="Okno ustawień"> |

Więcej widoków — szeroka siatka, wąskie okno i wersja angielska — znajduje się w [Documentation/SCREENSHOTS.md](Documentation/SCREENSHOTS.md). Zrzuty pochodzą z rzeczywistych widoków Avalonii renderowanych w trybie headless (Skia) i nie zawierają danych użytkownika. Można je odtworzyć przez `scripts/Capture-Screenshots.ps1`.

## Build i uruchamianie na Windows

Jednorazowo przygotuj środowisko testowe (Python 3.12+):

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r Tests\requirements.txt
```

Standardowy build:

```powershell
.\scripts\Build-Local.ps1
.\artifacts\current-debug\Wakebyte.exe
```

Skrypt wykonuje testy, tworzy wyłącznie Windows x64 Debug framework-dependent, podpisuje EXE i własną DLL lokalnym certyfikatem, sprawdza start programu, a następnie zapisuje źródła w prywatnym repozytorium https://github.com/baciany/Wakebyte. GitHub Actions uruchamia testy i tworzy aplikację jako artefakt `Wakebyte-Windows-x64-Debug-<numer>`, przechowywany przez 14 dni. Każdy standardowy build tworzy commit, także bez zmian źródeł, aby uruchomić nowy build GitHub. Błąd wysyłania jest zgłaszany; commit i wynik lokalny pozostają do ponowienia wysyłki.

GitHub wymaga dostępu do repozytorium i działającego uwierzytelniania Git Credential Manager. Zwykłe `dotnet build` nie wykonuje synchronizacji. Do kompilacji roboczej bez wysyłania użyj `-NoSync`. CI wyłącza synchronizację, aby nie tworzyć pętli.

Lokalne podpisywanie korzysta z istniejącego certyfikatu Bartku Software w magazynie użytkownika; inny odcisk można ustawić przez `WAKEBYTE_SIGNING_THUMBPRINT`. Klucz prywatny nie jest eksportowany. Na maszynie bez certyfikatu można jawnie użyć `-SkipSigning`. Artefakty GitHub są niepodpisane, bo CI nie otrzymuje prywatnego certyfikatu. Zaufanie Windows do lokalnego certyfikatu na innych komputerach wymaga osobnego sprawdzenia.

Folder framework-dependent wymaga .NET Runtime 10 x64 (`Microsoft.NETCore.App`), nie .NET Framework 4.x. Biblioteki i pliki środowiska są w `lib`, języki w `Lang`, informacje o zależnościach w `LICENSES`. Przenoś cały folder.

Podstawowa kompilacja źródeł na Windows/Linux:

```text
dotnet build Wakebyte.csproj -c Debug --no-self-contained
```

## Windows RTM

Na wyraźne zamówienie wydania uruchom `scripts/Build-RTM.ps1`. Skrypt wykonuje pełne testy, publikuje i podpisuje dwa foldery Release Windows x64 w `artifacts/RTM-1.0.0`: `Wakebyte-1.0.0-win-x64-framework-dependent` oraz `Wakebyte-1.0.0-win-x64-self-contained`. Nie tworzy lokalnych ZIP-ów ani paczek Linux.

Self-contained zawiera .NET w EXE i nie wymaga instalowania środowiska. Biblioteki natywne są osadzone i automatycznie rozpakowywane przez .NET do katalogu tymczasowego użytkownika. Tłumaczenia pozostają edytowalne w `Lang`. Oba warianty mają licencje, instrukcję `START.txt` i sumy SHA-256. Skrypt sprawdza uruchomienie i trzy cykle maksymalizacji/przywrócenia każdego wariantu, następnie usuwa wygenerowane `bin`, `obj`, cache fixture i poprzedni `current-debug`.

Źródła wydania są synchronizowane z GitHub. Tag `v1.0.0` uruchamia dodatkowo budowanie obu folderów RTM w GitHub Actions (artefakt przez 90 dni). Artefakty CI są niepodpisane; podpisanymi paczkami są foldery utworzone lokalnie. Certyfikat prywatny nie opuszcza komputera.

## Tłumaczenia

Cały język mieści się w jednym JSON. Skopiuj `Lang/EN_US.json`, zmień metadane i przetłumacz wartości. Otwórz ponownie Ustawienia, aby wykryć nowy język. Szczegóły: [Documentation/TRANSLATIONS.md](Documentation/TRANSLATIONS.md).

## Dane i poświadczenia

Windows: `%LOCALAPPDATA%\Wakebyte`. Linux: `LocalApplicationData`, zwykle `~/.local/share/Wakebyte`.

- `computers.json` — urządzenia, bez haseł i statusów chwilowych.
- `known-hosts.json` — zatwierdzone odciski kluczy SSH.
- `activity.json` — ostatnie 500 zdarzeń, z oryginalnymi tekstami i informacją do tłumaczenia.
- `settings.json` — język i motyw.
- `.bak` — poprzedni zapis; odzyskiwanie zachowuje uszkodzony oryginał jako `.corrupt-*`.

Hasła trafiają tylko do Windows Credential Manager albo Linux Secret Service przez `/usr/bin/secret-tool`. Hasło sudo nie jest zapisywane. Brak magazynu nie blokuje logowania bez zapamiętywania. Pierwszy i zmieniony klucz SSH wymagają zatwierdzenia przed uwierzytelnianiem. Konfiguracja i poświadczenia nie trafiają do repozytorium ani folderu aplikacji.

## Sterowanie urządzeniami

Podaj IP/host, MAC, właściwy broadcast i port UDP. SSH można wyłączyć albo wskazać oddzielny host i port. Test SSH wykonuje wyłącznie `whoami`. Wyłączenie i restart wymagają potwierdzenia, w którym widać polecenie.

Domyślne polecenia Windows to `shutdown.exe /s /t 0` i `/r /t 0`; Linux używa `/usr/bin/systemctl --no-block poweroff` / `reboot` z wybranym trybem sudo. Można podać własne polecenia, np. `sudo poweroff` i `sudo reboot`. Są wysyłane dokładnie jak wpisano. Jeśli sudo wymaga hasła, włącz przesyłanie hasła na stdin i użyj `sudo -S -p '' poweroff` / `sudo -S -p '' reboot`.

Status „Dostępny” oznacza odpowiedź ICMP lub otwarty port SSH na tym samym hoście. „Niepotwierdzony” nie dowodzi wyłączenia. Test logowania nie potwierdza praw do wyłączania. Anulowanie kończy oczekiwanie, ale nie cofa wysłanego polecenia. Zerwanie SSH podczas zamykania systemu jest wynikiem niepotwierdzonym, bez automatycznego ponawiania.

## Testy

```powershell
.\scripts\Test-Local.ps1
```

Można wskazać własny interpreter przez `-Python`. Wyniki są w `%LOCALAPPDATA%\Wakebyte-TestRuns`, poza konfiguracją aplikacji. Fixture SSH działa tylko na 127.0.0.1 i nie wykonuje poleceń systemowych. Zakres i wynik: [Tests/RESULTS.md](Tests/RESULTS.md). Następny etap na fizycznym Surface: [TESTY-URZADZENIE.md](TESTY-URZADZENIE.md).

Po porządkowaniu RTM lokalne środowisko testowe Pythona znajduje się w `%LOCALAPPDATA%\Wakebyte-BuildTools\python`, poza źródłami. `Test-Local.ps1` wykrywa je automatycznie, jeśli nie ma projektowego `.venv`. Zależności testowe i ich deklaracja pozostają zachowane.

## Struktura projektu

`Services` — sieć, SSH, poświadczenia, zapis i ustawienia. `Localization` / `Lang` — tłumaczenia. `Themes` — palety kolorów. Widoki XAML i obsługa okna są w katalogu głównym. `Tests` — fixture i testy integracyjne/UI. `scripts` / `build-support` — budowanie, podpisywanie, licencje i synchronizacja GitHub. `artifacts` — gotowe foldery aplikacji; `current-debug` powstaje tylko przy buildzie deweloperskim.

Przywracanie okna po maksymalizacji zachowuje poprzedni rozmiar i pozycję. Standardowy build sprawdza trzy cykle maksymalizacji/przywrócenia również w rzeczywistym oknie Windows. Kafelki oddzielają nazwę, adres, MAC, system i stan SSH; listy rozwijane mają zaokrąglony wygląd zgodny z motywem.

Przyciski mają wyśrodkowane pary ikon wektorowych i napisów oraz widoczne podświetlenie w obu motywach. Esc zamyka dziennik i ustawienia bez zapisywania; otwarta lista rozwijana jest zamykana pierwszym Esc.
