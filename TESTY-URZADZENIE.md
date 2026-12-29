# Test Wakebyte na rzeczywistym urządzeniu (Windows 11 / Surface Go 2)

Zakres 1.0: **Windows 11 x64** — desktop oraz tablet **Surface Go 2 przy skalowaniu 150%** (dotyk, pióro, obrót, klawiatura ekranowa). Linux i jego paczki są odłożone na przyszłość; nie traktuj kompilacji Linux jako potwierdzenia Windows.

Aplikacja jest gotowa do tego etapu. Najpierw użyj komputera w tej samej sieci LAN. Na nim musi działać serwer SSH, konto musi mieć odpowiednie uprawnienia, a Wake-on-LAN musi być skonfigurowane niezależnie w sprzęcie i systemie.

## 0. Uruchomienie standardowego builda

- Windows: `.\tools\Build-Local.ps1 -NoSync` tworzy `artifacts\build-<BuildID>\Wakebyte.exe` (Debug, Windows x64, framework-dependent, podpis lokalny jeśli jest certyfikat).
- Linux/cross: `./tools/build.sh` tworzy `artifacts/build-<BuildID>/Wakebyte.exe` (bez podpisu i bez smoke testu Windows).
- Build ID `YYMMDDNNN` jest w `build-state.json`, `START.txt` i w UI (`Beta · Build <ID>`). Folder framework-dependent jest płaski: `Wakebyte.exe`, `Wakebyte.dll`, pliki `.deps.json`/`.runtimeconfig.json` i zależności leżą obok siebie, a tłumaczenia w `Lang` i licencje w `LICENSES`; nie ma folderu `lib`.
- RTM tylko na wyraźne zamówienie: `.\tools\Build-RTM.ps1 -NoSync` → `artifacts\RTM-<wersja>\`. Nie używaj starego folderu `Releases\`.

## 1. Dodanie urządzenia i zapis

Dodaj nazwę, IP/nazwę hosta, opcjonalny adres zapasowy (np. Tailscale IP/MagicDNS), fizyczny MAC karty sieciowej, właściwy system i ikonę. Ustaw adres rozgłoszeniowy właściwy dla podsieci, np. `192.168.1.255` dla `192.168.1.0/24`; nie zakładaj końcówki `.255` dla każdej maski. W prostej sieci LAN możesz zacząć od domyślnego `255.255.255.255`.

Włącz SSH, podaj port (zwykle 22) i sposób logowania. Przy kluczu wskaż plik prywatny na komputerze, na którym działa Wakebyte. Sprawdź zawsze widoczne pola „Polecenie wyłączenia” i „Polecenie restartu” — domyślnie Windows ma `shutdown.exe /s /t 0` i `shutdown.exe /r /t 0`, a Linux `sudo poweroff` i `sudo systemctl reboot`. Dla Linuksa (odłożony scenariusz) konto musi mieć sudo bez hasła (NOPASSWD) albo polecenia niewymagające sudo; w 1.0 testuj głównie profile Windows.

Zapisz urządzenie, zamknij Wakebyte i uruchom ponownie. Nazwa, adres LAN, adres Tailscale, ikona, polecenia i ustawienia powinny pozostać. Po otwarciu okna status początkowo pokazuje `Sprawdzanie…`, a pierwsza sonda rusza od razu; kolejne odświeżenia są okresowe. Sprawdź plakietkę `LAN` lub `TAILSCALE` przy adresie, MAC i systemie oraz podpowiedź adresu z aktywnym endpointem.

## 2. Adres LAN, Tailscale i priorytet LAN

1. Ustaw `Adres LAN` (np. `192.168.1.50`) i `Adres Tailscale (opcjonalnie)` (np. `100.x.y.z` lub nazwę MagicDNS).
2. Gdy oba adresy odpowiadają, status i SSH powinny preferować adres LAN; na kafelku widnieje plakietka `LAN`, a podpowiedź pokazuje aktywny adres LAN.
3. Wyłącz/wyjdź z LAN albo zablokuj adres główny — sonda powinna przejść na adres Tailscale, plakietka zmienić się na `TAILSCALE`, a status/SSH korzystać z fallbacku.
4. Sprawdź wyszukiwanie po fragmencie adresu Tailscale.
5. Przy pierwszym połączeniu SSH przez fallback sprawdź osobne zatwierdzenie klucza hosta dla endpointu fallback (adres:port); błąd uwierzytelniania lub odrzucony klucz hosta nie może automatycznie przełączać na fallback.
6. Zapisz hasło bez zapamiętywania i z zapamiętywaniem; sprawdź, że po połączeniu przez fallback nadal używa właściwego kontekstu poświadczeń.

## 3. Test SSH bez wyłączania

Na kafelku urządzenia wybierz przycisk „Testuj” w dolnym rzędzie akcji (lub „Testuj połączenie SSH” w oknie edycji). Ikony edycji i usunięcia znajdują się w prawym górnym rogu kafelka. Wpisz użytkownika i hasło albo hasło klucza. Bez zaznaczania opcji zapamiętywania hasło nie jest utrwalane.

Przy pierwszym połączeniu porównaj pokazywany odcisk SHA256 z odciskiem klucza na zdalnym komputerze. Przykładowe odczytanie publicznego klucza serwera:

Windows, PowerShell na zdalnym komputerze:

```powershell
ssh-keygen -lf "$env:ProgramData\ssh\ssh_host_ed25519_key.pub" -E sha256
```

Linux, na zdalnym komputerze:

```sh
ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub -E sha256
```

Jeśli Wakebyte pokazuje inny typ klucza, sprawdź odpowiadający mu plik publiczny (np. `ssh_host_rsa_key.pub`). Nie kopiuj ani nie przesyłaj klucza prywatnego.

Po zatwierdzeniu powinno wykonać się `whoami` i pojawić się pływające powiadomienie sukcesu (ok. 5 s, z informacją o użytym adresie i trasie `LAN`/`TAILSCALE`). To nie potwierdza jeszcze prawa do wyłączenia lub restartu. Powtórz próbę z błędnym hasłem bez zapamiętywania: powinien pojawić się czytelny błąd jako powiadomienie (ok. 10 s, z przyciskiem zamknięcia), wpis w dzienniku, a aplikacja powinna pozostać responsywna.

## 4. Restart, wyłączenie i Wake-on-LAN

Zapisz pracę na zdalnym komputerze. Wybierz „Restart” i potwierdź nazwę urządzenia — w oknie potwierdzenia musi być widoczne dokładne polecenie z pola „Polecenie restartu”. Nie ma już okna hasła sudo ani trybów podnoszenia uprawnień. Na czas operacji pojawia się pływające powiadomienie z upływającym czasem i przyciskiem anulowania; po zakończeniu sukces znika automatycznie, a błąd zostaje około 10 s z przyciskiem zamknięcia i szczegółami w dzienniku.

- Wybierz „Wyłącz” i potwierdź, a następnie fizycznie sprawdź, czy komputer się wyłączył.
- Wybierz „Wybudź”: Wakebyte wyśle pakiet i będzie obserwować dostępność przez 60 s. Jeżeli start trwa dłużej, regularne sprawdzanie statusu nadal działa po zakończeniu obserwacji.
- Gdy komputer jest w tej samej prywatnej podsieci IPv4, WOL idzie bezpośrednio (UDP broadcast). Gdy jest poza lokalną podsiecią (np. tylko Tailscale) i ma skonfigurowany „Serwer pośredni WOL”, polecenie idzie przez SSH do relay; przy błędzie sieciowym wysyłki bezpośredniej aplikacja próbuje relay. Poza LAN bez relay pojawia się czytelny błąd.
- W Ustawieniach zapisz globalny „Domyślny szablon polecenia relay WOL” (np. `wakeonlan -i {ip} -p {port} {mac}`); w edycji urządzenia z relay sprawdź, że pole szablonu dziedziczy tę wartość i pozwala ją nadpisać. Placeholdery to `{mac}`, `{ip}`, `{broadcast}`, `{port}`; `{mac}` jest wymagany, szablon jednoliniowy do 1024 znaków.
- Na relay z domyślnym szablonem musi być zainstalowane `wakeonlan`; sprawdź też scenariusz błędu (brak `wakeonlan`, kod 127) — aplikacja ma pokazać czytelny błąd, nie udawać sukcesu.
- Relay loguje się własnymi danymi SSH i własnym zaufaniem klucza hosta; wykonuje polecenie dokładnie tak, jak zapisano w szablonie, bez automatycznego sudo ani hasła na stdin.
- Przy usuwaniu komputera używanego jako relay pojawia się ostrzeżenie z listą zależnych urządzeń i Tak/Nie: „Tak” czyści powiązania i usuwa relay, „Nie” anuluje.

Jeśli pakiet wysłano, a komputer nie wstał, sprawdź MAC aktywnej karty, adres broadcast, zasilanie karty po wyłączeniu oraz ustawienia Wake-on-LAN w UEFI/BIOS i sterowniku. Na Windows wpływ mogą mieć ustawienia zasilania/Fast Startup, a obsługa WoL przez Wi-Fi zależy od sprzętu.

## 5. Skanowanie sieci LAN (Windows 11)

1. Kliknij ikonę skanowania po lewej stronie przycisku „Dodaj komputer”.
2. Wybierz interfejs sieciowy (np. Ethernet/Wi-Fi z prywatną podsiecią IPv4) i system dodawanych urządzeń.
3. Uruchom „Skanuj” — sprawdź postęp, możliwość anulowania i brak wymogu uprawnień administratora.
4. Sprawdź, że wykrywane są tylko prywatne adresy IPv4 (`10/8`, `172.16/12`, `192.168/16`, `169.254/16`), podsieć większa niż `/24` jest ograniczana do `/24`, a liczba adresów nie przekracza 254; interfejsy loopback i tunele są pomijane.
5. Wyniki pokazują IP, MAC i nazwę hosta; urządzenia już na liście mają „Już na liście” i nie można ich ponownie zaznaczyć/dodać.
6. Zaznacz urządzenia i wybierz „Dodaj zaznaczone” — powinny zostać dodane od razu z wybranym systemem, broadcastem podsieci i domyślnymi wartościami WOL/SSH, bez automatycznego dodawania wszystkich wyników.

## 6. Import i eksport konfiguracji

1. Kliknij ikonę eksportu po lewej stronie „Dodaj komputer” („Eksportuj konfigurację…”): zapisz plik JSON `wakebyte.devices` v1. Sprawdź, że nie zawiera haseł, kluczy prywatnych, znanych hostów, ustawień ani dziennika; zawiera konfigurację urządzeń (w tym `user`, `keyPath`, `rememberUser`, adresy i relay).
2. Usuń lub zmień urządzenie, a następnie „Importuj konfigurację…”: przed zapisem sprawdź podsumowanie (nowe/zaktualizowane/pominięte duplikaty). Istniejące urządzenia są aktualizowane po `Id` z zachowaniem lokalnego znacznika zapamiętania sekretu.
3. Plik z duplikatem MAC/host: duplikat jest pomijany i zgłaszany. Plik z nieistniejącym relay: import kontynuuje, czyści to powiązanie i zgłasza to w podsumowaniu.
4. Plik uszkodzony, zbyt duży (>10 MB), z nieobsługiwaną wersją lub >2000 urządzeniami: import jest odrzucany bez zmiany listy. Anulowanie podsumowania nie zapisuje zmian.

## 7. Zapamiętywanie danych i bezpieczeństwo

Po udanym teście SSH zaznacz zapamiętanie użytkownika i — jeśli chcesz — hasła lub hasła klucza. Zamknij aplikację, uruchom ponownie i sprawdź logowanie bez ponownego wpisywania tych danych. Polecenia zasilania nie proszą o hasło sudo; po stronie zdalnej musi działać sudo NOPASSWD lub komenda bez sudo.

Następnie otwórz edycję urządzenia (ikona ołówka w prawym górnym rogu kafelka) i wybierz „Usuń zapamiętane dane logowania”. Kolejna operacja SSH powinna ponownie o nie zapytać. Sprawdź też zmianę ikony i usunięcie wpisu (ikona kosza w prawym górnym rogu).

Hasła trafiają wyłącznie do Windows Credential Manager; nie zapisuj ich w plikach JSON. Linux Secret Service/`secret-tool` jest odłożony do przyszłego zakresu.

## 8. Surface Go 2: dotyk, pióro, skala 150%

1. Ustaw skalę Windows 150%, sprawdź aplikację poziomo i pionowo, także po obrocie ekranu.
2. Przesuń okno palcem i piórem (Surface Pen) za wolny fragment górnej belki lub logo; sprawdź też zmianę rozmiaru piórem za krawędzie i narożnik. Sprawdź osobno mysz.
3. Zmień rozmiar palcem za krawędzie i dolny prawy uchwyt. Zmniejsz okno do 420 × 360; zamykanie, maksymalizacja i minimalizacja muszą pozostać dostępne.
4. Otwórz dodawanie komputera, skaner, stronę ustawień i logowanie SSH. Przewijaj palcem; przyciski zapisu/anulowania powinny pozostać dostępne. Sprawdź również z otwartą klawiaturą ekranową. Wywołaj operację i sprawdź czytelność pływającego powiadomienia oraz przycisku anulowania/zamknięcia.
5. Otwórz Ustawienia z sidebara (strona w głównym oknie, bez nowego okna), przełącz Ciemny / Jasny / System i zapisz. W trybie System zmień motyw Windows przy otwartej aplikacji. Sprawdź też Dziennik działań jako stronę w głównym oknie.
6. Przełącz Polski / English / System w Ustawieniach, zamknij aplikację i sprawdź zachowanie ustawień po ponownym uruchomieniu.
7. Sprawdź `Beta · Build <ID>` w panelu bocznym i Ustawieniach. Przy zgłoszeniu problemu podaj Build ID, numer Windows, rozdzielczość, skalę i orientację ekranu.

Automatyczne testy potwierdzają zdarzenia dotyku i układ w małych rozmiarach logicznych. Reakcję rzeczywistego sterownika dotykowego Surface, pióra i klawiatury ekranowej trzeba potwierdzić na urządzeniu.

## Oczekiwania wobec zdalnego systemu

Windows wykonuje `shutdown.exe /s /t 0` albo `shutdown.exe /r /t 0`, bez wymuszania zamknięcia aplikacji przez `/f`. Konto SSH musi mieć prawo wyłączania systemu; otwarte aplikacje lub polityki systemowe mogą zatrzymać operację. Dokumentacja: [OpenSSH Server na Windows](https://learn.microsoft.com/en-us/windows-server/administration/openssh/openssh_install_firstuse), [polecenie shutdown](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/shutdown).

Fedora/Debian (ścieżki Linux odłożone w 1.0) mają domyślnie `sudo poweroff` i `sudo systemctl reboot`; oba można edytować w oknie edycji. Polecenia są wysyłane dokładnie tak, jak wpisano, więc `sudo` musi działać bez hasła (NOPASSWD) albo trzeba użyć polecenia działającego bez niego. Wakebyte nie zmienia konfiguracji sudoers i nie przesyła hasła na stdin. Dokumentacja: [systemctl](https://www.freedesktop.org/software/systemd/man/latest/systemctl.html), [SSH na Debianie](https://wiki.debian.org/SSH), [OpenSSH Server Fedora](https://packages.fedoraproject.org/pkgs/openssh/openssh-server/).

## Co przekazać przy problemie

Podaj system zdalnego komputera, testowaną operację (w tym direct/relay/fallback oraz aktywną plakietkę `LAN`/`TAILSCALE`), dokładny komunikat z Wakebyte lub treść powiadomienia i wpis dziennika, czy komputer fizycznie zareagował oraz sposób uwierzytelniania. Wpis w dzienniku działań pomoże odróżnić problem połączenia, logowania, uprawnień i potwierdzenia dostępności. Nie przesyłaj haseł ani kluczy prywatnych.

## Jeśli pojawia się kod 127

Sprawdź system i polecenia w edycji urządzenia. Nazwa urządzenia „Debian” nie zmienia profilu systemu. Profil Windows wysyła domyślnie `shutdown.exe`, którego Debian zwykle nie ma. Przy profilu Debian polecenia domyślne to `sudo poweroff` i `sudo systemctl reboot`. Pola poleceń można zawsze edytować; nie dodajemy do nich automatycznie sudo i nie przesyłamy hasła. Kod 127 oznacza brak polecenia na zdalnym systemie — przy relay domyślnie brak `wakeonlan`.
