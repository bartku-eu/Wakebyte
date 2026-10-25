# Tłumaczenia Wakebyte

Wszystkie napisy interfejsu i komunikaty aplikacji są w jednym pliku JSON na język:

- `Lang/PL.json` — polski;
- `Lang/EN_US.json` — angielski i język zapasowy.

W gotowym folderze aplikacji `Lang` znajduje się obok `Wakebyte.exe`; pliki można edytować bez rekompilacji.

## Dodanie języka

1. Skopiuj cały `EN_US.json`, np. do `DE.json`.
2. Zmień metadane `code`, `culture`, `name`, np. na `DE`, `de-DE`, `Deutsch`. `code` musi być unikalny; `culture` musi być poprawnym identyfikatorem kultury .NET.
3. Tłumacz tylko wartości wewnątrz `strings`. Klucze po lewej zostają bez zmian.
4. Zachowaj znaczniki `{0}`, `{1}`, `{2}` oraz sekwencje `\n`. Nie tłumacz poleceń systemowych, np. `whoami`, `sudo`, ani nazw produktów.
5. Zapisz poprawny JSON w UTF-8. Otwórz ponownie Ustawienia i wybierz nowy język. Ponowne uruchomienie aplikacji także wykryje plik.

```json
{
  "code": "DE",
  "culture": "de-DE",
  "name": "Deutsch",
  "strings": {
    "ustawienia": "Einstellungen",
    "anuluj": "Abbrechen"
  }
}
```

Przykład jest skrócony. Do pełnego tłumaczenia użyj całego pliku angielskiego. Brakujące klucze korzystają z angielskiego, a błędne znaczniki formatu powodują użycie angielskiej wersji komunikatu. Uszkodzone pliki i powtarzające się kody są pomijane; Ustawienia pokazują informację o problemie.

Opcja „System” wybiera dokładny język systemu, następnie pasujący język regionalny (np. `de-AT` → `de-DE`), a na końcu angielski. Wybrany język jest zapamiętywany i zmienia otwarty główny interfejs od razu. Dziennik wyświetla rozpoznane akcje i komunikaty w aktualnie wybranym języku. Nowe wpisy zachowują klucz tłumaczenia i argumenty, a standardowe starsze wpisy PL/EN są rozpoznawane przy odczycie. Oryginalny tekst pozostaje zapisany; nieznane starsze komunikaty i nazwy urządzeń nie są automatycznie zmieniane.

Dodając nowy napis w kodzie, dopisz ten sam klucz do obu podstawowych plików. XAML używa `{loc:Tr Key=ustawienia}`, C# — `L.T("ustawienia")` lub `L.F("klucz", argumenty)`. Testy sprawdzają zgodność kluczy i znaczników PL/EN.
