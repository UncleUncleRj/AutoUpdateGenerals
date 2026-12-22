# Generals Auto-Updater: design

Date: 2026-12-20.

## Intent

A small Windows desktop app that keeps the community builds of Command & Conquer: Generals and Zero Hour
current. It reads which build is in each game folder, lists the releases of
[TheSuperHackers/GeneralsGameCode](https://github.com/TheSuperHackers/GeneralsGameCode/releases), says when a
newer one exists, and downloads and installs the chosen release on request, without freezing the window while
it works. It can also remove the community build again and have Steam put the original files back.

It is for one person's own machine: the owner of the two game installs.

## Facts this design rests on

All checked on 2026-12-20 against the live API and the owner's installs.

- **Releases are weekly builds.** Tags look like `weekly-2026-12-18`; the release name equals the tag. There are
  66, back to `weekly-2025-09-22`. None is a draft or pre-release.
- **`GET /repos/TheSuperHackers/GeneralsGameCode/releases?per_page=100`** returns them newest first, about
  500 KB. A release's `created_at` is the commit time of its tag; `published_at` is when the build was uploaded.
- **Every release has exactly one zip per game:** `generals-<tag>.zip` (about 31 MB) and `generalszh-<tag>.zip`
  (about 33 MB). Each asset entry carries `size`, `browser_download_url` and `digest` (`sha256:<hex>`).
- **The zips are flat** (no folders) and hold 16 to 18 files: the game exe, tool exes, two DLLs, and a `.pdb` for
  each. About 100 MB unpacked, most of it `.pdb` files. Only the newest zip was opened.
- **A release adds files beside the retail game; it does not replace the retail exe.** The community game exe is
  `generalsv.exe` for Generals and `generalszh.exe` for Zero Hour. Retail `Generals.exe` and `Game.dat` stay untouched.
  Two release files, `DebugWindow.dll` and `ParticleEditor.dll`, do replace retail DLLs of the same name.
  Uninstall deletes them with the other community files, and Steam's integrity check then restores the retail
  copies (seen on both games). In a folder that is not a Steam install they stay missing, which is what the
  manual-reinstall message is for.
- **Each community exe embeds the commit it was built from,** as consecutive NUL-terminated ASCII strings: the
  40-character lowercase hex commit hash, NUL padding (4 bytes in the samples), the first 7 characters of the
  hash, one NUL, the commit time as `YYYY-MM-DD HH:MM:SS +ZZZZ`, NULs, then the commit author's name.
  Read byte by byte in the builds of weekly-2026-12-18 and weekly-2026-11-20 (offset 0x508790 in the newer
  `generalsv.exe`). Not checked in older builds. The gap is not all NULs.
- **That hash equals the commit the release tag points to.** `GET /repos/.../tags?per_page=100` returns tags with
  their commit hashes (67 today, every release among them). `GET /repos/.../commits/<tag>` returns one tag's hash.
- **Windows version info is not usable.** The 2026-12-18 exe has it (`1.7.601.1 4873570`); the 2026-11-20 exe has none.
- **Registry holds the install folders** (32-bit view of `HKLM`, value `InstallPath`):
  `SOFTWARE\Electronic Arts\EA Games\Generals` and
  `SOFTWARE\Electronic Arts\EA Games\Command and Conquer Generals Zero Hour`.
- **Telling the two games apart:** a Generals folder has `INI.big`; a Zero Hour folder has `INIZH.big`.
- **Retail files in the owner's folders** (none of them is in a release zip today): `BINKW32.DLL`,
  `BrowserEngine.dll`, `Game.dat`, `Generals.dat`, `Generals.exe`, `langdata.dat`, `mss32.dll`, `P2XDLL.DLL`,
  `patchget.dat`, `patchw32.dll`, `steam_api.dll`, `WorldBuilder.exe`, and the `*.big` archives.
- **The owner's Steam folders are writable without administrator rights.**
- **Both installs are Steam installs.** A Steam game folder is `<library>\steamapps\common\<installdir>`, and
  `<library>\steamapps\appmanifest_<appid>.acf` holds `"appid"` and `"installdir"` for it. Here: Generals is
  app 2229870 (`Command and Conquer Generals`), Zero Hour is app 2732960 (`Command & Conquer Generals - Zero Hour`).
- **`steam://validate/<appid>`** opens Steam and starts its integrity check for that app. The check restores
  missing or changed game files and leaves extra files alone, which is why the community files are removed first.
- **Community files in the current zips.** Both games: `DebugWindow.dll`, `ParticleEditor.dll`, `guiedit.exe`,
  `imagepacker.exe`, `mapcachebuilder.exe`. Generals only: `generalsv.exe`, `W3DViewV.exe`, `WorldBuilderV.exe`.
  Zero Hour only: `generalszh.exe`, `W3DViewZH.exe`, `WorldBuilderZH.exe`, `wdump.exe`. Each has a `.pdb` of the
  same name. Older zips were not opened and may differ.
- Unauthenticated GitHub API calls are limited to 60 an hour per IP address.
- **The app's own releases** are on [UncleUncleRj/AutoUpdateGenerals](https://github.com/UncleUncleRj/AutoUpdateGenerals/releases),
  tagged `v<major>.<minor>.<patch>` (the first is `v1.0.0`). Each has one asset, `AutoUpdateGenerals.App.exe`
  (about 62 MB, the self-contained single-file publish), with `size` and `digest` like the game assets.
  `GET /repos/UncleUncleRj/AutoUpdateGenerals/releases/latest` returns the newest one that is not a draft or
  pre-release.
- **Windows lets a running exe be renamed but not overwritten or deleted.** The renamed file can be deleted once
  its process has exited.

## Goals

- Show, per game, which build is installed: a release name, "Vanilla", or "Not Detected".
- List the available releases, newest first, and say when one newer than the installed build exists.
- Download and install the chosen release in the background, with progress shown inside the release box.
- After installing, read the folder again and show what is really there.
- Remove the community build on request and start Steam's integrity check.

## Non-goals

- Updating without a click, running in the tray, or checking on a schedule.
- Replacing the updater itself without a click. It downloads its own update by itself, but swaps it in only on
  Apply & Restart.
- Managing mods, or passing launch options to the game.
- Backing up or rolling back files. (Going back to an older release is done by choosing it in the list.)
- Waiting for Steam's integrity check to finish, or reporting its result. Steam shows that itself.
- Restoring original files for a game that was not installed through Steam.
- Asking for administrator rights. If a folder cannot be written, the app says so.
- GitHub sign-in or tokens.

## Anti-goals

- Avoid writing, moving or deleting a retail game file: only files named in the release zip are written, and
  only community files are deleted. This is best effort, not a hard rule: Steam's integrity check restores
  retail files, and a non-Steam user is told to reinstall them. The guards that exist stay; no extra work is
  owed for retail protection alone.
- Never report what is installed from memory. The installed build is always read from the exe on disk.
- Never install a download whose size or SHA-256 does not match what GitHub reported.

## Approaches

**How to tell which build is installed.** This is the decision the rest depends on.

1. *Read the commit hash embedded in the exe* (chosen). Works for any build, including ones installed by hand or
   by another tool. Needs no record of the app's own past actions. Costs a scan of a 6 MB file.
2. *Read the Windows version info.* One API call, but older builds have none, including the ones installed today.
3. *Remember what the app installed* (a marker file). Simple, but wrong the moment anyone copies files by hand,
   and it cannot recognise an install the app did not make.

**Which UI toolkit.**

1. *WPF* (chosen). The release box that doubles as a progress bar is a restyled combo box: a green rectangle
   under its text, in markup.
2. *WinForms.* Lighter to start, but its combo box would have to be drawn by hand to show a fill behind the text.

## Design

### Projects

| Project | Kind | Holds |
|---|---|---|
| `AutoUpdateGenerals.Core` | class library | everything below except the window; no UI references |
| `AutoUpdateGenerals.App` | WPF app | the window and its two row view models |
| `AutoUpdateGenerals.Tests` | xUnit | tests for Core |

All three target `net10.0-windows` (the supported long-term release; its runtime is installed, and the installed
.NET 11 SDK builds and tests it: checked). Core needs the Windows target for the registry. No third-party
packages in Core or App.

### Game definitions

| | Generals | Zero Hour |
|---|---|---|
| Community exe | `generalsv.exe` | `generalszh.exe` |
| Marker file | `INI.big` | `INIZH.big` |
| Release asset | `generals-<tag>.zip` | `generalszh-<tag>.zip` |
| Registry key | `…\EA Games\Generals` | `…\EA Games\Command and Conquer Generals Zero Hour` |

### Detecting the installed build

Given a folder and a game:

| Folder contains | Result | Label |
|---|---|---|
| nothing, or no marker file for this game | NotDetected | "Not Detected" in red |
| the other game's marker file only | NotDetected | "Not Detected" in red; status names the game found |
| marker file, no community exe | Vanilla | "Vanilla" in green |
| community exe with an embedded commit hash | Community build | release name in green |
| community exe with no readable hash | Unknown build | "Unknown build" in green |

The hash is found by scanning the exe bytes for 40 lowercase hex characters, then a gap of 1 to 64 bytes, then
a timestamp in the form above. The gap must start and end with a NUL, and may hold only NULs and lowercase hex
characters; every run of hex characters in it must be a prefix of the hash (the short hash). The timestamp and
gap rules keep a stray 40-character hex string from matching.
The exe is read whole into memory for the scan. The registry is read through the 32-bit view explicitly, so the
app can be built as a 64-bit program.

The release name comes from matching the hash against the releases' hashes. A hash that matches none (a
self-built build, or one older than the list) is shown as its first 7 characters plus the commit date, for
example `1f876ba (2026-11-19)`. The same fallback is used when the release list could not be fetched.

Known limit: if a release embeds the hash differently, or not at all, that build reads as "Unknown build".
There is no second detection method.

### Fetching the releases

One fetch makes two API calls: `releases?per_page=100` and `tags?per_page=100`. Together they give, for each
release, its tag, commit time, commit hash and the asset for each game. Requests send a generic `User-Agent` and
nothing that identifies the owner. The two rows share one fetch when the window opens. Pressing Re-check always
fetches again.

Only the newest 100 releases are listed. A release whose tag is missing from the tag page has no hash yet; it is
fetched with `commits/<tag>` when that release is about to be installed, because verification needs it.

Failures (no network, rate limit, unexpected JSON) show in the row's status, leave the release box empty or as
it was, and leave the detected version label alone: local detection does not depend on the network.

### Is a newer release available

Compare the installed build with the newest release that has an asset for the game:

| Installed | Newer available |
|---|---|
| NotDetected | no |
| Vanilla, or Unknown build | yes |
| hash equals the newest release's | no ("Up to date") |
| hash differs, embedded commit time later than the newest release's commit time | no ("Newer than latest release") |
| hash differs otherwise | yes |

### The release box

A drop-down in each row listing every fetched release that has an asset for that game, newest at the top, by tag
name. The entry for the installed build is marked "(installed)".

- The newest release is selected when the list first loads, and again whenever a fetch finds a release newer than
  the one that was at the top. Otherwise a re-check keeps the owner's selection.
- When a newer release is available (table above), the newest entry is shown in bold, in the list and in the
  closed box, and the line "New Version Available!" appears in green under the box. Otherwise nothing is bold
  and the line is hidden.
- While its row is downloading or installing, the box is locked and a green fill with a lime leading edge grows from its left edge behind
  the text, easing to each new value: once from 0 to 100% for the download, and again for the install. The text stays readable over the fill.
- The box is also locked while checking and when no game is detected.

### The action button

It acts on the release selected in the box.

| Selected release | Button |
|---|---|
| none, or no game detected | "Download", disabled |
| is the installed build | "Re-install" |
| its verified zip is already on disk | "Install" |
| anything else | "Download" |

"Download" only downloads; the button then becomes "Install", and a second click installs.

"Re-install" does the whole job on one click: it downloads the zip (skipped if a verified one is on disk), then
installs it and verifies, with no second click. The release box fills once for the download and again for the
install. If the download fails, nothing is installed.

Choosing an older release than the installed one is allowed: select it and press "Download", then "Install".
There is no confirmation: only community files are replaced, and the newer release stays in the list.

### Downloading

To `%LocalAppData%\AutoUpdateGenerals\downloads\<tag>\<asset name>`, written as `<asset name>.part` and renamed
when its size and SHA-256 match the release's. A mismatch deletes the file and reports an error. A download
that receives no bytes for 60 seconds stops with "Download was interrupted." and its `.part` file is deleted. When it
finishes, the button becomes "Install". A verified zip left from an earlier run counts as downloaded.
A zip is deleted once its install has been verified; if it cannot be deleted, the install still counts as verified. Leftover `.part` files are deleted at startup.

### Installing

1. If the selected release has no hash yet, fetch it. Stop if that fails.
2. Unpack the zip to a new temporary folder. Entry names are reduced to their file name, so nothing can be
   written outside that folder. If any entry has the name of a retail file (the list above, compared without
   regard to case, plus any `*.big`), stop before writing anything and report the name.
3. Check that the community game exe in the game folder can be opened for writing. If not, stop with
   "Close the game and try again." Delete any `*.tmp` left in the game folder by an earlier interrupted install
   whose name matches a zip entry.
4. Copy each unpacked file into the game folder: write it as `<name>.tmp`, then rename over the target. The
   community game exe is written last, so a failure part-way leaves the old exe beside its old files.
5. Delete the temporary folder.
6. Record the names of the files written, per game folder, in
   `%LocalAppData%\AutoUpdateGenerals\installed-files.json`. Names add up across installs. Uninstall uses them.
7. Run detection again. If the hash equals the selected release's, the install is verified and the row is
   refreshed. If not, the row shows "Install could not be verified" and the button offers "Install" again.

A failure part-way leaves a mix of old and new files. After a failed install, re-install or uninstall the row
reads the folder again and shows what is there, with the error as its status, and Install can be retried.
An access-denied error says to run the app as administrator or pick a writable folder.

### Uninstalling

An "Uninstall" button at the right end of each row. It is enabled when a community exe is in the folder
(a Community or Unknown build) and the row is not busy.

There is no confirmation box. Pressing it changes its text to "Confirm? 3...", then "Confirm? 2...", then
"Confirm? 1...", one second each, and then back to "Uninstall". Pressing it again while it counts down
confirms; letting it run out does nothing. A second click that comes less than 400 ms after the first is taken
as part of a double-click and ignored. Anything that makes the row busy or disables the button ends the
countdown. On confirming:

1. Check that the community game exe can be opened for writing. If not, stop with "Close the game and try again."
2. Work out which files to remove: the community file names for this game (the list in the facts above, with
   their `.pdb` files) plus every name recorded for this folder by earlier installs. A name that is a retail
   file, or that contains a path, is never removed.
3. Delete each of those that exists, and any `<name>.tmp` beside it, clearing a read-only attribute first. The
   community game exe is deleted last, so a failure part-way still shows as installed and Uninstall can be retried.
4. Forget the names recorded for this folder. Names that cannot be forgotten are left behind; that does not fail
   the uninstall.
5. Run detection again. "Vanilla" means it worked. Anything else shows "Uninstall could not be verified" and
   stops here.
6. Find the Steam app id: the folder must be `...\steamapps\common\<name>`, and an `appmanifest_*.acf` in
   that `steamapps` folder must name `<name>` as its `installdir`. If found, open `steam://validate/<appid>`
   and show "Please wait for Steam to finish verifying files". If the folder is not a
   Steam install, show "The mod has been removed, you will need to reinstall Vanilla files manually." If Steam cannot be started,
   show "Removed, but Steam could not be started. Verify the game files in Steam yourself."

The app does not wait for Steam. Downloaded zips are left alone. Uninstall shows no progress fill: it takes
under a second.

### Play buttons

Two buttons at the bottom right of the window, under the rows: "Play Generals" and "Play Zero Hour".
Each starts the game in its row's folder, off the window's thread, and is greyed out when no game is detected
there or while that row is checking, downloading, installing or uninstalling.

| Detected | What Play starts |
|---|---|
| Community or Unknown build | the community exe (`generalsv.exe` / `generalszh.exe`), with the game folder as its working folder |
| Vanilla, Steam install | `steam://rungameid/<appid>` (the retail game is started through Steam) |
| Vanilla, not a Steam install | `Generals.exe` in the game folder |
| Not Detected | nothing; the button is disabled |

The app does not watch the game. If the game cannot be started, the row's status shows "Could not start the game."

### Row status

The status indicator is a small coloured dot with a short text, beside the Re-check button.

| State | Dot | Text |
|---|---|---|
| Checking | grey | "Checking…" |
| No game detected | red | "No game found" (or "This is a Zero Hour folder") |
| Up to date | green | "Up to date" |
| Newer than latest release | green | "Newer than latest release" |
| Newer release available | amber | no text: "New Version Available!" under the release box says it |
| Downloading | blue | "Downloading 62%" |
| Downloaded | amber | "Ready to install", only while the selected release is the one downloaded |
| No releases | red | "No releases found." |
| Installing | blue | "Installing 40%" |
| Uninstalling | blue | "Uninstalling…" |
| Uninstalled | amber | the Steam message from the section above, until the next check |
| Error | red | the message |

### Updating the app itself

The app's version is the `<Version>` in `AutoUpdateGenerals.App.csproj`. A release of the app is tagged
`v` plus that version, so the two must be raised together.

**Check.** Once at startup, off the window's thread, the app calls `releases/latest` on its own repository (one
call, with the same generic `User-Agent`). It offers an update when all of these hold:

- the tag reads `v<major>.<minor>.<patch>` (the `v` may be missing) and that version is later than the running
  one, comparing major, minor and patch;
- the release has an asset named `AutoUpdateGenerals.App.exe` with a size and a SHA-256 digest;
- the app is running as the published single exe. A build run from the source tree (`dotnet run`, or any exe with
  `AutoUpdateGenerals.App.dll` beside it) never offers an update.

Anything else, including no network, a rate limit or unexpected JSON, shows nothing and is not reported.

**Download.** When an update is offered, it starts downloading at once, to
`%LocalAppData%\AutoUpdateGenerals\app-update\<tag>\AutoUpdateGenerals.App.exe`, through the same downloader as
the game zips: written as `.part`, verified against the size and SHA-256, a 60-second stall stops it. A verified
file left from an earlier run is used again without downloading. Leftover `.part` files there are deleted at
startup, and so is any downloaded update whose version is not later than the running one.

**Apply & Restart.** The button can be pressed at any time once the update is offered.

- While the download is still running, pressing it shows a small spinning ring in the button and the app waits.
  The update is applied as soon as the download is verified. Pressing it again while it waits does nothing.
- If the download fails, the button is disabled and the strip says so (below). Restarting the app tries again.
- Applying swaps the exe first, off the window's thread, so a failure leaves the rows working:
  1. Check the downloaded file against the size and SHA-256 again. Stop if it differs.
  2. Delete `<exe>.old` beside the running exe if it is there, then rename the running exe to `<exe>.old`.
  3. Copy the downloaded file to the running exe's path. If that fails, rename `<exe>.old` back and stop.
  4. Close the window the way closing it by hand does: game downloads are cancelled, and a running install or
     uninstall is allowed to finish.
  5. Once the window has closed, start the new exe with the same command-line arguments (so `--settings` carries
     over). If it cannot be started, nothing more is done: the swapped exe runs the next time the app is opened.
  6. The new copy deletes `<exe>.old` at startup, retrying for a few seconds while the old process exits, and
     leaving it for the next start if it still cannot. It also deletes the downloaded update.
- A failure in steps 1 to 3 stops before the app closes, leaves the running exe in place, and shows the error in the strip. A
  folder that cannot be written says: "Auto Updater could not be updated: its folder cannot be written. Move the
  app to a folder you can write to, or download the new version from GitHub."

**The update strip.** It sits at the top right of the window, above the Generals row, right-aligned with the row's
end. When no update is offered it takes no space and the window looks as before. When one is offered it appears
and the window grows to fit it, then stays fixed at that height.

```
                                                     ┃ Downloading Auto Updater version 1.1.0   [▓▓▓▓▓▓▓░░░░░]  [ ◜ Apply & Restart ]
┌ Generals plate ──────────────────────────────────────────────────────────────────────────────────────────────────────┐
```

- One plate in the row plates' colour, with a thin line border, and a 2 px brass bar down its left edge. The bar
  is the same mark that the release list uses for an item.
- Text, then gauge, then button, left to right, centred vertically. The text always names "Auto Updater", so it
  is not mistaken for news about the game builds.
- The gauge is a slim dark well (about 160 by 6 px) with the release box's fill: green with a lime leading edge,
  easing to each new value.
- The button is the green action button. While it waits for the download, a 12 px ring sits to the left of its
  text: a dim full circle with a quarter-arc in the button's text colour (lime would be lost on the green), turning
  once a second. With Windows animations off the arc stands still.

| State | Text | Gauge | Button |
|---|---|---|---|
| Downloading | "Downloading Auto Updater version 1.1.0" | fills 0 to 100% | "Apply & Restart", enabled |
| Waiting to apply | "Downloading Auto Updater version 1.1.0" | fills | ring + "Apply & Restart", ignores clicks |
| Ready | "Auto Updater version 1.1.0 is ready" | full | "Apply & Restart", enabled |
| Applying | "Restarting Auto Updater…" | full | ring + "Apply & Restart", ignores clicks |
| Download failed | "Auto Updater version 1.1.0 could not be downloaded. Restart the app to try again." in red | hidden | disabled |
| Apply failed | the error, starting "Auto Updater could not be updated:", in red | full | "Apply & Restart", enabled (tries again) |

Automation ids: `AppUpdate.Status`, `AppUpdate.Progress`, `AppUpdate.Apply`.

### Window

Fixed height, wide (1440 px by default, never narrower than 1320 px), resizable in width only. It always opens in
the centre of the monitor the mouse pointer is on. One row per game, left to right: game name, folder location,
Browse, release box, Re-check, status, detected version, action button, Uninstall. Under the rows, at the right:
Play Generals, Play Zero Hour. On the same line, at the left: the text link "The Super Hackers on Github" with a
small open-in-browser icon after it, which opens `https://github.com/TheSuperHackers` in the default browser.

```
┌ Generals Auto-Updater ───────────────────────────────────────────────────────────────────────────────────────────────────┐
│ Generals   C:\…\Command and Conquer Generals  [Browse…] [ weekly-2026-12-18 (bold)    ▾] [Re-check] ●                   weekly-2026-11-20  [Download] [Uninstall] │
│                                                          New Version Available!                                              │
│ Zero Hour  C:\…\Generals - Zero Hour          [Browse…] [▓▓▓▓▓▓▓▓▓ weekly-2026-12-18  ▾] [Re-check] ● Downloading 62%   Vanilla            [Download] [Uninstall] │
│ The Super Hackers on Github ↗                                                      [Play Generals] [Play Zero Hour] │
└──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

- Look: a dark gunmetal window with one plate per game. The release box is an inset dark well that holds the fill, so it
  reads as a gauge. Play buttons are brass, the action button is green, and Uninstall turns
  red while it asks for confirmation. The font is Bahnschrift, falling back to Segoe UI, and the title bar and the window
  border are coloured to match where Windows 11 allows it.
- Icon: a brass star over a green progress bar on a gunmetal plate, on the exe and the window. `tools\make-icon.ps1`
  draws it and writes `AutoUpdateGenerals.App\app.ico`.
- The folder location cannot be typed in. Only Browse changes it. A long path that does not fit starts with an
  ellipsis and keeps its end, and is shown in full in a tooltip. With no folder it reads "No folder selected".
- Choosing a folder with Browse saves the path and re-checks that row.
- Browse, Re-check and Uninstall are disabled while their row is downloading, installing or uninstalling.
- The two rows work independently: one can download while the other installs.
- Closing the window cancels any download and deletes its `.part` file. While a row is installing, the window
  stays open until that install finishes (a few seconds), then closes.

### Startup and settings

Paths are kept in `%AppData%\AutoUpdateGenerals\settings.json`. At startup each row's folder is filled in from
the saved path, or on first run from the registry key above, or left empty if the key is missing. Both rows then
check themselves.

The app accepts `--settings <file>` to use a different settings file. It exists so the app can be exercised
against sandbox folders without touching the real game folders.

### Tests

Core is tested without the network or a real game folder:

- hash extraction from byte arrays (found, absent, hex string with no timestamp, hash at the very end of the file)
- folder detection against temporary folders (each row of the detection table)
- release and tag JSON parsing from saved samples of the real responses, including a release with no tag match
- the newer-available decision (each row of its table) and the action-button decision (each row of its table)
- Re-install as one operation (downloads then installs; skips the download when a verified zip exists; installs
  nothing when the download fails)
- download verification through a stub HTTP handler (good, wrong size, wrong hash)
- install against temporary folders (files copied, retail files untouched, locked exe reported, zip entry with a
  path in its name flattened, zip entry with a retail file's name refused before anything is written)
- uninstall against temporary folders (community and recorded files removed, retail and unrelated files
  untouched, a recorded retail name or path ignored, locked exe reported with nothing removed, game exe last)
- finding the Steam app id in a temporary `steamapps` layout, and the three Steam outcomes through a fake launcher
- what Play starts (each row of its table)
- the app-update decision (tag forms, older, equal and later versions, a missing or unverified asset, a source-tree
  build) and its JSON parsing through a stub HTTP handler
- the exe swap against a temporary folder (new file in place and `.old` beside it, a stale `.old` replaced, a
  failed copy puts the old exe back, a mismatched download is refused before anything is renamed, `.old` cleaned
  up at the next start)

The window itself is checked by running the app against the real folders.

## Not specified

- Class and file names inside each project, and how the view models are wired.
- Exact colours, spacing and fonts, within the layout above.
- How the combo box is restyled to carry the fill.
- How progress is throttled so the window is not flooded with updates.
- The wording of error messages not given here.
