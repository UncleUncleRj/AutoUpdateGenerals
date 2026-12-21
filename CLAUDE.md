# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Status

No code exists yet. The repository holds this file and the design:
[docs/superpowers/specs/2026-12-20-generals-auto-updater-design.md](docs/superpowers/specs/2026-12-20-generals-auto-updater-design.md).
The design is the source of truth for behaviour, window layout and state tables. Read it before building or
changing anything, and change it when a decision changes.

When the solution is scaffolded, replace the "Planned commands" section with commands that have been run, and
delete this section.

## What this is

A Windows desktop app (C#, WPF) for one person's machine. It has one row each for Command & Conquer: Generals
and Zero Hour. Each row shows the game folder, the community build installed there, and a drop-down of the
releases of `TheSuperHackers/GeneralsGameCode`; it downloads and installs the selected release in the background.
An Uninstall button removes the community files and starts Steam's integrity check.

## Planned layout

| Project | Kind | Holds |
|---|---|---|
| `AutoUpdateGenerals.Core` | class library | detection, GitHub client, download, install, settings. No UI references |
| `AutoUpdateGenerals.App` | WPF app | the window and one view model per game row |
| `AutoUpdateGenerals.Tests` | xUnit | tests for Core, with no network and no real game folder |

All three target `net10.0-windows`. The implementation plan is
[docs/superpowers/plans/2026-12-20-generals-auto-updater.md](docs/superpowers/plans/2026-12-20-generals-auto-updater.md).

No third-party packages in Core or App. Everything that can be decided without a window belongs in Core, so it
can be tested: which build is installed, whether a newer release exists, what the action button offers.

## Planned commands

Not yet run; the projects do not exist.

```powershell
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~<TestClassOrMethodName>"   # one test
dotnet run --project AutoUpdateGenerals.App
```

The machine has .NET SDKs 7.0, 8.0 and 11.0 and the .NET 10 desktop runtime, but no .NET 10 SDK. The 11.0 SDK
builds and tests `net10.0-windows` projects (checked), but its templates emit `net11.0`: edit the `.csproj`
after `dotnet new`.

## Facts about the releases and the games

Checked against the live GitHub API and real installs on 2026-12-20. These are not discoverable from the code.

- Releases are weekly builds tagged `weekly-YYYY-MM-DD`. Each has exactly two assets, `generals-<tag>.zip` and
  `generalszh-<tag>.zip`, and each asset entry has `size` and `digest` (`sha256:<hex>`).
- A zip is flat (no folders): the game exe, tool exes, two DLLs and their `.pdb` files.
- A release is installed **beside** the retail game. The community exes are `generalsv.exe` (Generals) and
  `generalszh.exe` (Zero Hour). The retail `Generals.exe` and `Game.dat` are never part of a release.
- **"Vanilla" means a real game folder with no community exe.** A Generals folder is recognised by `INI.big`,
  a Zero Hour folder by `INIZH.big`.
- **The installed build is identified by the commit hash embedded in the community exe**, as consecutive
  NUL-terminated ASCII strings: 40 lowercase hex characters, NUL padding, the first 7 characters of the hash,
  one NUL, then the commit time as `YYYY-MM-DD HH:MM:SS +ZZZZ`. That hash is the commit its release tag points
  to. Read byte by byte in the 2026-11-20 and 2026-12-18 builds; older builds were not checked.
- Windows file version info cannot be used: builds before December 2026 have none.
- A release's `created_at` is its tag's commit time; `published_at` is the upload time.
- `releases?per_page=100` and `tags?per_page=100` together give every release's tag, hash and assets in two calls.
- Install folders are in the 32-bit view of `HKLM`, value `InstallPath`, under
  `SOFTWARE\Electronic Arts\EA Games\Generals` and
  `SOFTWARE\Electronic Arts\EA Games\Command and Conquer Generals Zero Hour`.
- The unauthenticated GitHub API allows 60 calls an hour per IP address. Do not add calls per row or per release.
- A Steam game folder is `<library>\steamapps\common\<installdir>`; `appmanifest_<appid>.acf` in that
  `steamapps` folder gives the app id. Generals is 2229870 and Zero Hour is 2732960, but read the id from the
  manifest. `steam://validate/<appid>` starts Steam's integrity check, which restores game files and leaves
  extra files alone.

## Rules that must hold

- Avoid touching retail game files. Only files named in the release zip are written, an install stops before
  writing anything if a zip entry has a retail file's name or an unsafe name, and uninstall deletes only
  community file names. The owner treats this as best effort, not a hard rule (Steam's integrity check restores
  retail files), so keep the guards but do not add work for retail protection alone.
- Never open a `steam://` address from a test or while checking a change. Tests use a fake launcher.
- Never report what is installed from memory. Read the exe on disk every time, including after an install.
- Never install a download whose size or SHA-256 differs from what GitHub reported.
- Requests to GitHub carry a generic `User-Agent` and nothing that identifies the user.
- No work on the UI thread that touches the disk or the network.

## Working in this repository

- Tests must not touch the real game folders or the network. Use temporary folders, byte arrays and a stub
  HTTP handler. Saved samples of the real API responses serve as fixtures.
- Running the app against the real game folders changes them. Do that only when asked to.
- The Bash tool here is Git Bash: it has `curl` and `unzip` but no `strings`.
