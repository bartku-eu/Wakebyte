# Wakebyte — roadmapa

## Najbliższe kroki

1. Potwierdź checkout, `git status`, remote i brak nieśledzonego folderu `Releases/`.
2. Uruchom `dotnet --info` i pełne `tools/Test-Local.ps1`; bieżący wynik 78/78. Build ID jest w `build-state.json` i w UI (`RC · Build <ID>`).
3. Zbuduj standardowy Windows x64 folder (`tools/Build-Local.ps1 -NoSync` na Windows albo `tools/build.sh` na Linux/cross) i sprawdź `artifacts/build-<BuildID>/` (Debug framework-dependent, płaski układ bez `lib`, `Lang`/`LICENSES`).
4. Na Windows 11 desktop i Surface Go 2 przy 150% sprawdź scenariusz z `TESTY-URZADZENIE.md`: touch, pen, resize, orientacja, klawiatura ekranowa, motyw, język, skan LAN, adres LAN/Tailscale i plakietka trasy, relay WOL z globalnym szablonem i `{ip}`, pływające powiadomienia, edytowalne polecenia SSH bez sudo/hasła oraz import/eksport.
5. Faza RC (`RC · Build 261230013`) jest przygotowana; przeprowadź testy natywne Windows 11 / Surface Go 2 150% na paczce `Releases/Wakebyte-RC-261230013/`, a po akceptacji właściciela rozważ RTM i ewentualne paczki.

## Później

- Po RTM zaplanuj Linux (buildy, testy, paczki, Secret Service) jako osobny update — poza zakresem 1.0.
- Windows installer (`.exe`/`.msi`), licencja aplikacji, publiczny release i auto-update wymagają decyzji właściciela.
- Dodaj ręczne testy DPI 125%/150%, sleep/resume i rozłączonego SSH na Surface Go 2.
- Rozważ bezpieczny przykład konfiguracji urządzenia bez prawdziwych adresów/sekretów.
- Utrzymuj test zgodności kluczy i placeholderów języków oraz testy importu/eksportu/skanera/relay.
- Rozważ lepszą diagnostykę WOL/ping/SSH bez zmiany obecnego modelu statusów.

## Otwarte decyzje

- Licencja aplikacji i publiczna prezentacja repozytorium (repozytorium pozostaje prywatne).
- Instalator Windows i ewentualny publiczny GitHub Release przy RTM 1.0.0.
- Czy i kiedy zaplanować Linux po RTM.
- Czy certyfikat podpisu ma być zaufany na komputerach docelowych, czy służy tylko testom.
- Czy źródłowy target wersji `1.0.0` ma pozostać dla pierwszego RTM (bieżące założenie), czy wymaga innej decyzji.

## RC release

- Opublikowano GitHub Release `rc-261230013` z paczkami ZIP Framework-Dependent i Self-Contained dla Windows x64; repozytorium jest publiczne.
