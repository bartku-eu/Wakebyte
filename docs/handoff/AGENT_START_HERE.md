# Wakebyte — start dla nowego agenta

## Czytanie

Czytaj kolejno dokumenty wymagane w `AGENTS.md`: `AGENTS.md`, `Project.md`, `Release.md`, `Structure.md`, `Github.md`, `Design.md`, `Environment.md`, `profiles/avalonia.md`. Następnie: `README.md`, `TESTY-URZADZENIE.md`, `tests/Wakebyte.Checks/RESULTS.md`, `docs/TRANSLATIONS.md`, `docs/SCREENSHOTS.md`, pliki `docs/handoff/` i kod.

## Pierwsze sprawdzenia

```powershell
git status --short
git log -5 --oneline
dotnet --info
```

Potwierdź `src/Wakebyte/Wakebyte.csproj`: techniczna wersja `1.0.0`, target `net10.0`, Avalonia 12.1.4, SSH.NET 2026.0.0, automatyczny przydział Build ID (`AllocateBuildId`) i stan w `build-state.json`. Nie modyfikuj `%LOCALAPPDATA%\Wakebyte` w testach i nie umieszczaj sekretów w repo. Główny cel: Windows 11 x64 desktop + Surface Go 2 150%; Linux odłożony po RTM.

## Pierwszy krok

Uruchom:

```powershell
.\tools\Test-Local.ps1
```

Jeśli nie ma `.venv`, skrypt może użyć `%LOCALAPPDATA%\Wakebyte-BuildTools\python\Scripts\python.exe`; w przeciwnym razie zastosuj instrukcje z `README.md` (Paramiko z `tests/Wakebyte.Checks/requirements.txt`). Nie wykonuj prawdziwych komend poweroff/reboot; fixture działa tylko na 127.0.0.1. Standardowy build to `.\tools\Build-Local.ps1 -NoSync` (albo `./tools/build.sh` w kontenerze Linux) i zapisuje `artifacts/build-<BuildID>/`. Folder `Releases/` nie jest używany.

Po zielonych testach wybierz jedno zadanie roadmapy. Przed zmianą UX, danych, zależności, publikacji lub GitHub uzyskaj decyzję użytkownika, jeśli nie wynika ona jednoznacznie z prośby. W raporcie podaj pliki, komendy, Build ID, wynik i pominięte testy. Bez commit/tag/push/release poza zasadami `Github.md` i bez akceptacji właściciela.
