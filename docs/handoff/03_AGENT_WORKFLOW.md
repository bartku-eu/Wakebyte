# Wakebyte — workflow agent–człowiek

## Agent wykonuje samodzielnie

Odczyt repozytorium i statusu Git, diagnozę oraz poprawki w ustalonym zakresie, testy regresyjne usług/UI, aktualizację dokumentacji/tłumaczeń i lokalne buildy zgodne z prośbą.

## Wymagana decyzja użytkownika

Zatrzymaj się przed zmianą domyślnych komend zdalnych, formatu danych, modelu poświadczeń, UX/produktu, zależności, platformy, uprawnień lub procesu publikacji. Zapytaj przed usuwaniem danych, historii Git, źródeł, tagiem/commitem/pushem/release albo realną operacją poweroff/reboot/WOL. Nie zgaduj przy niejednoznacznym wymaganiu.

## Cykl pracy

1. Przeczytaj `AGENTS.md`, `Project.md`, `Release.md`, `Structure.md`, `Github.md`, `Design.md`, `Environment.md`, `profiles/avalonia.md` (kolejność jak w `AGENTS.md`), `README.md` i `git status`.
2. Wyznacz zakres; przy większej zmianie przedstaw krótki plan. Standardowe buildy zużywają Build ID — nie resetuj `build-state.json`.
3. Zmień małą liczbę plików; nie przepisuj działających modułów.
4. Uruchom testy zakresu, kompilację/publikację i smoke test, gdy zmienia się UI/build; Build ID musi być w `build-state.json` i w raporcie.
5. Sprawdź `git diff --check`, sekretów, śledzonych plików użytkownika i artefaktów.
6. Raportuj pliki, powód, komendy, wynik, pominięte testy, Build ID i ograniczenia. Nie oznaczaj akceptacji etapu za właściciela.

## Weryfikacja

- Pełna ścieżka: `tools/Test-Local.ps1`; fixture Paramiko działa tylko lokalnie/loopback. Bieżący wynik: **78 checks passed** (2026-12-30; wcześniejsze 74, 71 i 55 są historyczne).
- UI: `tools/Test-Local.ps1 -FeaturesOnly`.
- Standardowy build bez synchronizacji: `tools/Build-Local.ps1 -NoSync` (Windows) lub `tools/build.sh` (Linux/cross) → `artifacts/build-<BuildID>/`.
- RC: `tools/Build-RC.ps1 -NoSync` (Windows) lub `tools/build-rc.sh` (Linux/cross, niepodpisany) → `Releases/Wakebyte-RC-<BuildID>/` (framework-dependent + self-contained, sumy SHA-256).
- RTM: `tools/Build-RTM.ps1 -NoSync` tylko po wyraźnej prośbie; wynik w `artifacts/RTM-<version>/`.
- Zrzuty: `tools/Capture-Screenshots.ps1`.
- Nie używaj realnego `%LOCALAPPDATA%\Wakebyte` w testach; stosuj katalog tymczasowy.
- Brak środowiska lub certyfikatu raportuj jawnie, nie maskuj przez ciche pominięcie. Kompilacja Linux/cross-publish nie jest weryfikacją Windows/Surface.
