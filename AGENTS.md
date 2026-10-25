# Wakebyte development

- C# / .NET 10 / Avalonia. Keep Windows and Linux compatibility.
- During development build only Debug framework-dependent. Do not create Release, self-contained packages or ZIPs until explicitly requested.
- The standard complete build is `scripts/Build-Local.ps1`: tests, signed Windows Debug folder, startup verification, source commit/push and GitHub Actions artifact. It uploads to the user's private `baciany/Wakebyte` repository by default. Use `-NoSync` only for intermediate local verification. Plain `dotnet build` is a compiler check, not the complete build pipeline.
- Keep all user-facing text in `Lang/PL.json` and `Lang/EN_US.json`; preserve keys/placeholders and stable persisted device identifiers. Document language additions in `Documentation/TRANSLATIONS.md`.
- Never commit user configuration, passwords, private keys or signing private keys. User data lives outside this checkout. Do not invoke actual remote shutdown/reboot during automated tests; use the loopback SSH fixture.
- Local signing uses Windows Certificate Store via `scripts/Sign-Local.ps1`. CI uses `-SkipSigning` and never receives the private certificate.
- Preserve third-party license notices in packaged folders. Windows Debug layout keeps libraries in `lib`, language files in `Lang`.
- When explicitly requested, `scripts/Build-RTM.ps1` creates both signed Windows x64 Release folders, tests startup, removes generated build directories, and syncs sources. Self-contained uses a single EXE with native extraction; framework-dependent uses `lib`. Push the matching `v<version>` tag to build both RTM artifacts in GitHub Actions. Routine development still uses Debug.
