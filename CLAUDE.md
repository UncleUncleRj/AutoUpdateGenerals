# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

The design in [docs/design.md](docs/design.md) is the source of truth for behaviour, window layout and exact UI text. Read it before changing anything, and
change it when a decision changes.

## What this is

A Windows desktop app (C#, WPF) for one person's machine. It has one row each for Command & Conquer: Generals
and Zero Hour. Each row shows the game folder, the community build installed there, and a drop-down of the
releases of `TheSuperHackers/GeneralsGameCode`; it downloads and installs the selected release in the background.
An Uninstall button removes the community files and starts Steam's integrity check. Two Play buttons start each game.

## Layout

| Project | Kind | Holds |
|---|---|---|
| `AutoUpdateGenerals.Core` | class library | detection, GitHub client, download, install, settings. No UI references |
| `AutoUpdateGenerals.App` | WPF app | the window, one view model per game row, and the release-box template |
| `AutoUpdateGenerals.Tests` | xUnit | tests for Core, with no network and no real game folder |

All three target `net10.0-windows`. The solution file is `AutoUpdateGenerals.slnx`.

No third-party packages in Core or App. Everything that can be decided without a window belongs in Core, so it
can be tested: which build is installed, whether a newer release exists, what the action button offers.

How Core fits together: `InstallDetector` reads a game folder (`CommitScanner` finds the commit in the exe).
`ReleaseFeed` shares one `GitHubClient` fetch between both rows. `UpdateRules` holds every decision and every
status and button text, as pure functions. `Downloader` and `DownloadStore` fetch and verify a zip. `Installer`
and `Uninstaller` change the game folder. `UpdateService` chains them and detects again afterwards.
The app's own update: `AppUpdateClient` reads the app's latest release, `AppUpdateRules` decides what is offered and
what the strip says, `ExeSwapper` replaces the running exe with a verified download, and `AppUpdater` chains them.

How App fits together: `MainViewModel` owns two `GameRowViewModel`s (Generals, Zero Hour) and the startup that fills
them in. A row view model owns everything its row does: check, download, install, re-install, uninstall (with its
three-second confirm countdown) and Play. It calls `UpdateService` on a background thread and changes its own
properties only on the UI thread. `GameRowView` is the one row layout, used twice. The release box is a restyled
`ComboBox` (`ReleaseBox` in `App.xaml`) with a progress bar behind its text; `Progress` sets the fill.
`AppUpdateViewModel` drives the update strip at the top right (check, download, Apply & Restart; `App.xaml.cs` starts
the new exe after the window has closed). Closing the window cancels downloads and waits for a running install or
uninstall to finish.

## Commands

```powershell
dotnet build      # must show 0 warnings: TreatWarningsAsErrors is on
dotnet test
dotnet test --filter "FullyQualifiedName~<TestClassOrMethodName>"   # one test
dotnet run --project AutoUpdateGenerals.App
dotnet run --project AutoUpdateGenerals.App -- --settings <file>    # use this settings file, not the real one

# One exe for a release, in publish\standalone (about 62 MB, needs no .NET install).
dotnet publish AutoUpdateGenerals.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=embedded -o publish/standalone

# Opt-in live test: downloads a real release (about 31 MB) and installs it into a temp folder.
$env:AUG_LIVE = '1'; dotnet test --filter "FullyQualifiedName~LiveSmokeTests"; Remove-Item Env:AUG_LIVE

# Start the built app, wait for both rows to finish checking, print what the window shows, close it.
tools\ui-check.ps1 -Exe <built exe>
tools\ui-check.ps1 -Exe <built exe> -Settings <file> -Click Generals.Action -WaitFor "Generals.Status=Up to date"
```

`ui-check.ps1` reads the window through UI Automation by automation id (`Generals.Status`, `ZeroHour.Action`, ...)
and closes only the process it started. Its switches:

| Switch | Meaning |
|---|---|
| `-Exe <path>` | the built `AutoUpdateGenerals.App.exe` (required) |
| `-Settings <file>` | passed to the app as `--settings`; without it the app uses the real settings file |
| `-TimeoutSeconds <n>` | how long to wait for the window and the first check (default 60) |
| `-Select "<id>=<text>"` | before clicking, choose the release-box item whose text starts with `<text>` |
| `-Click <id>` | invoke that button once, after the first check |
| `-Confirm` | with `-Click`: after 1 s check the button reads `Confirm? ...` and invoke it again |
| `-WaitFor "<id>=<text>"` | after the click, wait until that element reads exactly `<text>`, then print |
| `-WaitTimeoutSeconds <n>` | how long `-WaitFor` may take (default 180) |

Without `-Select` and `-Click` it touches nothing. Run it with `-Exe` alone against the real folders; anything that clicks
needs `-Settings` pointing at a sandbox folder.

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
- Two release files, `DebugWindow.dll` and `ParticleEditor.dll`, do replace retail DLLs of the same name.
  Uninstall deletes them with the other community files and Steam's integrity check restores the retail
  copies (seen on both games). In a folder that is not a Steam install they stay missing.
- **"Vanilla" means a real game folder with no community exe.** A Generals folder is recognised by `INI.big`,
  a Zero Hour folder by `INIZH.big`.
- **The installed build is identified by the commit hash embedded in the community exe**, as consecutive
  NUL-terminated ASCII strings: 40 lowercase hex characters, NUL padding, the first 7 characters of the hash,
  one NUL, then the commit time as `YYYY-MM-DD HH:MM:SS +ZZZZ`. That hash is the commit its release tag points
  to. Read byte by byte in the 2026-11-20 and 2026-12-18 builds; older builds were not checked.
- Windows file version info cannot be used: builds before December 2026 have none.
- A release's `created_at` is its tag's commit time; `published_at` is the upload time.
- `releases?per_page=100` and `tags?per_page=100` together give every release's tag, hash and assets in two calls.
- The app's own releases are in `UncleUncleRj/AutoUpdateGenerals`, tagged `v<major>.<minor>.<patch>`, with one
  asset `AutoUpdateGenerals.App.exe`. `<Version>` in `AutoUpdateGenerals.App.csproj` must equal the tag.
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
- Any file name taken from a zip or from `installed-files.json` goes through `SafeFileName.IsPlain` before it
  touches a game folder. Windows strips trailing dots and spaces (`Generals.exe.` is `Generals.exe`), and
  `Path.Combine` drops the folder for a name like `C:x`.
- Test helpers, to reuse: `TestFolder` (temp folder), `StubHandler` (fake HTTP), `FakeExe` (bytes with an
  embedded commit; `BuildLikeRelease` mirrors a real exe), `TestGame` (fake game folder, zip and Steam layout),
  `ListProgress`.
- A test that holds a file open cannot mimic a running game, which locks its exe through a mapped image. Such
  tests prove the refusal path, not that a running game is noticed.
- Run the live test after changing detection or install. The unit tests use synthetic exes; only the live
  test reads a real one.
- One public type per file, named after the type.
- **No meta notes in the repository.** Code, comments, docs and commit messages say what the program does and
  why. They never say how the work was done: no task or step numbers, no plans or progress, no review rounds,
  no "fixed after…" history. The co-author trailer on a commit is the one exception.
