# Test Wakebyte na rzeczywistym urządzeniu

Aplikacja jest gotowa do tego etapu. Najpierw użyj jednego komputera w tej samej sieci LAN. Na nim musi działać serwer SSH, konto musi mieć odpowiednie uprawnienia, a Wake-on-LAN musi być skonfigurowane niezależnie w sprzęcie i systemie.

## 1. Dodanie urządzenia i zapis

Uruchom `Wakebyte.exe` z wybranego folderu w `artifacts\RTM-1.0.0` (self-contained nie wymaga instalacji .NET). Przy kompilacji deweloperskiej plik znajduje się w `artifacts\current-debug`. Dodaj nazwę, IP/nazwę hosta, fizyczny MAC karty sieciowej, właściwy system i ikonę. Ustaw adres rozgłoszeniowy właściwy dla podsieci, np. `192.168.1.255` dla `192.168.1.0/24`; nie zakładaj końcówki `.255` dla każdej maski. Możesz zacząć od domyślnego `255.255.255.255` w prostej sieci LAN.

Włącz SSH, podaj port (zwykle 22) i sposób logowania. Przy kluczu wskaż plik prywatny na komputerze, na którym działa Wakebyte. Dla Linuksa wybierz sposób uzyskania uprawnień. Na początek zwykle najłatwiej sprawdzić `sudo — zapytaj o hasło do tej operacji`, jeśli konto ma już uprawnienia sudo.

Zapisz urządzenie, zamknij Wakebyte i uruchom ponownie. Nazwa, adresy, ikona i ustawienia powinny pozostać. Poczekaj na odświeżenie statusów (do około 15 s).

## 2. Test SSH bez wyłączania

W menu `•••` wybierz „Testuj połączenie SSH”. Wpisz użytkownika i hasło albo hasło klucza. Bez zaznaczania opcji zapamiętywania hasło nie jest utrwalane.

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

Po zatwierdzeniu powinno wykonać się `whoami` i pojawić potwierdzenie poprawnego logowania. To nie potwierdza jeszcze prawa do wyłączenia lub restartu.

Powtórz próbę z błędnym hasłem bez zapamiętywania: powinien pojawić się czytelny błąd, a aplikacja powinna pozostać responsywna.

## 3. Restart

Zapisz pracę na zdalnym komputerze. Wybierz „Restart” i potwierdź nazwę urządzenia. Na Linux z opcją sudo z hasłem pojawi się osobne pole hasła sudo (nie jest zapamiętywane).

Obserwuj, czy urządzenie rzeczywiście uruchamia się ponownie. Wakebyte obserwuje dostępność przez maksymalnie 90 s. Bardzo szybki restart albo blokada ICMP może uniemożliwić potwierdzenie przerwy w dostępności — aplikacja nie powinna wtedy twierdzić, że restart został na pewno potwierdzony.

## 4. Wyłączenie i Wake-on-LAN

Wybierz „Wyłącz” i potwierdź. Sprawdź fizycznie, czy komputer się wyłączył. Następnie wybierz „Wybudź”. Wakebyte wyśle pakiet i będzie obserwować dostępność przez 60 s. Jeżeli start trwa dłużej, regularne sprawdzanie statusu nadal działa po zakończeniu obserwacji.

Jeśli pakiet wysłano, a komputer nie wstał, sprawdź MAC aktywnej karty, adres broadcast, zasilanie karty po wyłączeniu oraz ustawienia Wake-on-LAN w UEFI/BIOS i sterowniku. Na Windows wpływ mogą mieć ustawienia zasilania/Fast Startup, a obsługa WoL przez Wi-Fi zależy od sprzętu.

## 5. Zapamiętywanie danych

Po udanym teście SSH zaznacz zapamiętanie użytkownika i — jeśli chcesz — hasła lub hasła klucza. Zamknij aplikację, uruchom ją ponownie i sprawdź logowanie bez ponownego wpisywania tych danych. Przy sudo z hasłem nadal wymagane będzie osobne hasło do bieżącej operacji.

Następnie wybierz „Usuń zapamiętane dane logowania” w menu urządzenia. Kolejna operacja SSH powinna ponownie o nie zapytać. Sprawdź też edycję urządzenia, zmianę ikony i usunięcie wpisu.

Linux: zapamiętywanie wymaga programu `secret-tool` i działającego magazynu Secret Service w sesji użytkownika. Bez nich testuj logowanie bez zapamiętywania. Pakiet dostarczający narzędzie na Debianie to zwykle `libsecret-tools`, a na Fedorze `libsecret`.

## Oczekiwania wobec zdalnego systemu

Windows wykonuje `shutdown.exe /s /t 0` albo `shutdown.exe /r /t 0`, bez wymuszania zamknięcia aplikacji przez `/f`. Konto SSH musi mieć prawo wyłączania systemu; otwarte aplikacje lub polityki systemowe mogą zatrzymać operację. Dokumentacja: [OpenSSH Server na Windows](https://learn.microsoft.com/en-us/windows-server/administration/openssh/openssh_install_firstuse), [polecenie shutdown](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/shutdown).

Fedora/Debian wykonują `/usr/bin/systemctl --no-block poweroff` albo `/usr/bin/systemctl --no-block reboot`, z wybranym wariantem sudo lub bez niego. Domyślna opcja `sudo` bez pytania wymaga wcześniej nadanych odpowiednich uprawnień; Wakebyte nie zmienia konfiguracji sudoers. Dokumentacja: [systemctl](https://www.freedesktop.org/software/systemd/man/latest/systemctl.html), [SSH na Debianie](https://wiki.debian.org/SSH), [OpenSSH Server Fedora](https://packages.fedoraproject.org/pkgs/openssh/openssh-server/).

## Co przekazać przy problemie

Podaj system zdalnego komputera, testowaną operację, dokładny komunikat z Wakebyte, czy komputer fizycznie zareagował oraz sposób uwierzytelniania i wybrany tryb sudo. Wpis w dzienniku działań pomoże odróżnić problem połączenia, logowania, uprawnień i potwierdzenia dostępności. Nie przesyłaj haseł ani kluczy prywatnych.

## Jeśli pojawia się kod 127

Sprawdź system w edycji urządzenia. Nazwa urządzenia „Debian” nie zmienia profilu systemu. Profil Windows wysyła shutdown.exe, którego Debian zwykle nie ma. Przy profilu Debian polecenia domyślne używają systemctl. Możesz też włączyć własne komendy, np. `sudo poweroff` oraz `sudo reboot`; nie dodajemy do nich ponownie sudo. Jeśli wymagane jest hasło sudo, użyj opisanej w README opcji przesyłania hasła na stdin i poleceń z `sudo -S`.


## Surface Go 2: dotyk, skala i ustawienia

1. Ustaw skalę Windows 150%, sprawdź aplikację poziomo i pionowo, także po obrocie ekranu.
2. Przesuń okno palcem i piórem za wolny fragment górnej belki lub logo. Sprawdź osobno mysz.
3. Zmień rozmiar palcem za krawędzie i dolny prawy uchwyt. Zmniejsz okno; zamykanie, maksymalizacja i minimalizacja muszą pozostać dostępne.
4. Otwórz dodawanie komputera, ustawienia i logowanie SSH. Przewijaj palcem; przyciski zapisu/anulowania powinny pozostać na dole okna. Sprawdź również z otwartą klawiaturą ekranową.
5. Przełącz Ciemny / Jasny / System. W trybie System zmień motyw Windows przy otwartej aplikacji.
6. Przełącz Polski / English / System, zamknij aplikację i sprawdź zachowanie ustawień po ponownym uruchomieniu.
7. Sprawdź wersję/build w Ustawieniach. Przy zgłoszeniu problemu podaj ten numer, rozdzielczość, skalę i orientację ekranu.

Automatyczne testy potwierdzają zdarzenia dotyku i układ w małych rozmiarach logicznych. Reakcję rzeczywistego sterownika dotykowego Surface i klawiatury ekranowej trzeba potwierdzić na urządzeniu.
