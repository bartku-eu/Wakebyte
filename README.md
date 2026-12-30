<p align="center">
  <img src="assets/icons/wakebyte_logo.png" width="128" alt="Wakebyte" />
</p>

<h1 align="center">Wakebyte</h1>

<p align="center">
  A LAN client for Windows — Wake-on-LAN (directly or via SSH), remote shutdown and restart, network scanning and connection/configuration management.
</p>

<p align="center">
  Status: <strong>RC</strong> · Build <strong>261230013</strong> · Windows 11 x64 (desktop + Surface Go 2 at 150%)
</p>

<p align="center">
  <a href="README.pl.md">Polski</a>
</p>

## Screenshots

| Main window — dark | Main window — light |
|:--:|:--:|
| <img src="docs/Screenshots/main-dark-pl.png" width="480" alt="Main window in the dark theme"> | <img src="docs/Screenshots/main-light-pl.png" width="480" alt="Main window in the light theme"> |

| Edit computer | Settings |
|:--:|:--:|
| <img src="docs/Screenshots/editor-dark-pl.png" width="480" alt="Computer edit form"> | <img src="docs/Screenshots/settings-dark-pl.png" width="480" alt="Settings in the main window"> |

| Network scan | Wide grid |
|:--:|:--:|
| <img src="docs/Screenshots/scan-dark-pl.png" width="480" alt="Network scan"> | <img src="docs/Screenshots/main-grid-dark-pl.png" width="480" alt="Wide tile grid"> |

More views and the English UI: [docs/SCREENSHOTS.md](docs/SCREENSHOTS.md). Screenshots are headless renders of real Avalonia views (Skia).

## Features

- **Computers and actions:** device tiles with edit/delete, SSH test, wake, restart and power-off actions; per-device editable SSH shutdown/restart commands (no automatic sudo).
- **Wake-on-LAN:** direct UDP packet or relay through another SSH host with a template such as `wakeonlan -i {broadcast} -p {port} {mac}` and `{mac}`, `{ip}`, `{broadcast}`, `{port}` placeholders; automatic LAN/Tailscale route selection.
- **SSH and security:** password or key authentication, host-key verification on first connect and blocking after a key change; secrets only in Windows Credential Manager or Linux Secret Service (never in config files).
- **LAN scanning:** private IPv4 subnets only (capped at `/24` and 254 addresses), ping + `arp -a`, optional hostname resolution, interface and OS selection, manually adding selected devices.
- **Configuration import/export:** `wakebyte.devices` JSON v1 without passwords, keys or known-hosts; merge by stable `Id`, change summary and duplicate skipping; 10 MB / 2000-device limit.
- **Interface:** light/dark/system theme, PL/EN/system languages (extra JSON language files), tile grid, narrow navigation rail, toasts, activity log, pen and touch support.

## Releases

Current prerelease: **[Wakebyte RC · Build 261230013](https://github.com/bartku-eu/Wakebyte/releases/tag/rc-261230013)** — Windows 11 x64.

| Package | What it is | Requirement |
| --- | --- | --- |
| [Wakebyte-RC-261230013-Windows-x64-Framework-Dependent-requires-NET-10-Runtime.zip](https://github.com/bartku-eu/Wakebyte/releases/download/rc-261230013/Wakebyte-RC-261230013-Windows-x64-Framework-Dependent-requires-NET-10-Runtime.zip) | Application only; uses the .NET runtime installed on the machine | .NET 10 Runtime (x64) installed |
| [Wakebyte-RC-261230013-Windows-x64-Self-Contained-includes-NET-10.zip](https://github.com/bartku-eu/Wakebyte/releases/download/rc-261230013/Wakebyte-RC-261230013-Windows-x64-Self-Contained-includes-NET-10.zip) | Application with the complete .NET 10 runtime bundled | None — extract and run `Wakebyte.exe` |

Each ZIP contains one clearly named folder with `Wakebyte.exe`, `Lang/`, `LICENSES/`, `START.txt` and `SHA256SUMS.txt`; extract it to a writable folder and run `Wakebyte.exe`. SHA-256 checksums and release notes are attached to the GitHub Release. These cross-published RC builds are unsigned, so Windows SmartScreen may warn on first launch.

## Tech stack

| Area | Details |
| --- | --- |
| Language | C# / .NET 10 |
| UI | Avalonia UI 12.1.4, custom controls |
| SSH | SSH.NET 2026.0.0 |
| Platform | Windows 11 x64 (desktop + Surface Go 2 at 150%); Linux deferred |
| Tests | C# console checks + local Paramiko/SSH fixture; 78/78 automated loopback/headless checks; owner accepted Windows/Surface results (2026-12-25) |
| Build | `YYMMDDNNN` in `build-state.json`; current `RC · Build 261230013` |

## Build and tests

```powershell
.\tools\Build-Local.ps1
.\artifacts\build-<BuildID>\Wakebyte.exe
.\tools\Test-Local.ps1
```

`Build-Local.ps1` allocates a Build ID, runs tests, builds a flat Windows x64 Debug framework-dependent folder (EXE, DLL, `.deps.json`, `.runtimeconfig.json` and dependencies beside the EXE; `Lang/` and `LICENSES/` remain), signs the EXE and root DLL with a local certificate when available, smoke-checks startup and writes `artifacts/build-<BuildID>/` while keeping the three newest builds. Requires .NET Runtime 10 x64. On Linux, `tools/build.sh` prepares the same folder without signing or the Windows smoke test. `-NoSync` / `-SkipSigning` skip GitHub sync or signing. RC packages: `tools/Build-RC.ps1` (Windows signed/smoke-tested) or `tools/build-rc.sh` (Linux cross-publish, unsigned) writes both framework-dependent and self-contained Windows x64 folders to `Releases/Wakebyte-RC-<BuildID>/` with SHA-256 checksums.

## Limitations

- Windows 11 x64 is the only supported target; Linux is deferred until after RTM. Real-device and Surface Go 2 tests were accepted by the owner, but manual checks of scanning, relay, notifications and pen input are still recommended before release. sudo passwords are not stored; the account needs NOPASSWD for the chosen commands. No installer or public code signing yet.

## Documentation

[Project.md](Project.md) · [Release.md](Release.md) · [Structure.md](Structure.md) · [Github.md](Github.md) · [Design.md](Design.md) · [docs/SCREENSHOTS.md](docs/SCREENSHOTS.md) · [docs/TRANSLATIONS.md](docs/TRANSLATIONS.md) · [TESTY-URZADZENIE.md](TESTY-URZADZENIE.md) · [tests/Wakebyte.Checks/RESULTS.md](tests/Wakebyte.Checks/RESULTS.md)

## License

MIT — see [LICENSE](LICENSE).

© 2026 BARTKU.EU · [bartku.eu](https://bartku.eu) · [github.bartku.eu](https://github.bartku.eu)
