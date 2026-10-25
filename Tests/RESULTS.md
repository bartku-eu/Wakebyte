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
