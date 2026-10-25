# Wakebyte

Klient LAN w C# / .NET 10 z Avalonia UI 12.1.4 i SSH.NET 2026.0.0. Wake-on-LAN, wyłączanie i restart przez SSH, własne polecenia, hasło lub klucz SSH, zapis urządzeń i dziennik działań.

## Bieżąca wersja

0.2.0-dev. Numer wersji i unikalny identyfikator buildu są widoczne w Ustawieniach; wersja jest także w bocznym panelu szerokiego okna. Motyw: Ciemny / Jasny / System. Język: Polski / English / System, z wykrywaniem dodatkowych plików tłumaczeń.

Interfejs przełącza na wąski pasek nawigacji poniżej 900 jednostek szerokości, układa akcje w kolejnych wierszach i przewija zawartość. Minimalne główne okno to 420 × 360 jednostek; wszystkie okna dopasowują się do dostępnego obszaru ekranu i skali systemu. Kafelki urządzeń tworzą elastyczną siatkę (minimalna szerokość 400 jednostek, odstęp 12); na szerokim ekranie mieszczą się 4, 5 lub więcej kolumn. Nazwa i wspólny wiersz statusu hosta/SSH tworzą dwie linie po prawej stronie ikony, bez tła. System jest delikatnym dopiskiem obok adresu IP; na wąskim kafelku przechodzi do kolejnej linii. Liczniki na górze działają jako filtry; aktywny ma zieloną ramkę. Okna mają zieloną ramkę i zaokrąglone rogi, a przewijanie korzysta z cienkiego, zanikającego uchwytu bez strzałek. Przesuwanie belką oraz zmiana rozmiaru krawędziami i dolnym prawym uchwytem obsługują mysz, dotyk i pióro.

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

Folder wymaga .NET Runtime 10 x64 (`Microsoft.NETCore.App`), nie .NET Framework 4.x. Biblioteki i pliki środowiska są w `lib`, języki w `Lang`, informacje o zależnościach w `LICENSES`. Przenoś cały folder. Ten układ sprawdzono dla wersji framework-dependent; układ self-contained będzie przygotowany i osobno zweryfikowany przy zamówionym Release.

Nie utworzono teraz Release, wersji self-contained ani paczek Linux. Podstawowa kompilacja źródeł na Windows/Linux:

```text
dotnet build Wakebyte.csproj -c Debug --no-self-contained
```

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

## Struktura projektu

`Services` — sieć, SSH, poświadczenia, zapis i ustawienia. `Localization` / `Lang` — tłumaczenia. `Themes` — palety kolorów. Widoki XAML i obsługa okna są w katalogu głównym. `Tests` — fixture i testy integracyjne/UI. `scripts` / `build-support` — budowanie, podpisywanie, licencje i synchronizacja GitHub. `artifacts/current-debug` — jedyny bieżący folder testowy, zastępowany przy kolejnym buildzie.

Przywracanie okna po maksymalizacji zachowuje poprzedni rozmiar i pozycję. Standardowy build sprawdza trzy cykle maksymalizacji/przywrócenia również w rzeczywistym oknie Windows. Kafelki oddzielają nazwę, adres, MAC, system i stan SSH; listy rozwijane mają zaokrąglony wygląd zgodny z motywem.

Przyciski mają wyśrodkowane pary ikon wektorowych i napisów oraz widoczne podświetlenie w obu motywach. Esc zamyka dziennik i ustawienia bez zapisywania; otwarta lista rozwijana jest zamykana pierwszym Esc.
