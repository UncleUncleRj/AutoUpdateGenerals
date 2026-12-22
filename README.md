# Generals Auto-Updater

A small Windows app that keeps Command & Conquer: Generals and Zero Hour up to date with the community builds
from [TheSuperHackers/GeneralsGameCode](https://github.com/TheSuperHackers/GeneralsGameCode/releases).

It finds your game folders, shows which build is installed in each, and downloads and installs the release you
pick. The community build is installed beside the original game, so the original stays playable.

## Download

Get `AutoUpdateGenerals.App.exe` from the [Releases page](../../releases) and run it. There is nothing to
install. It needs 64-bit Windows 10 or 11.

The exe is not code-signed, so Windows SmartScreen may warn you the first time. Choose **More info**, then
**Run anyway**.

## Using it

Each game has one row.

- **Folder:** found automatically at startup. Use **Browse…** if the app did not find it or picked the wrong one.
- **Release list:** every weekly release, newest first. "New Version Available!" appears under the list when a
  newer build than yours is out.
- **Download, then Install:** installs the selected release. You can pick an older release the same way.
- **Re-install:** shown when the selected release is the one already installed. It downloads and installs in
  one click.
- **Re-check:** looks for new releases and reads the installed build again.
- **Uninstall:** removes the community files, then asks Steam to verify the game files so the originals are
  put back. Click it, then click again while it reads "Confirm?" to go ahead.
- **Auto Updater update:** when a new version of this app is out, a strip appears at the top right. It
  downloads the new version by itself; **Apply & Restart** switches to it.
- **The Super Hackers on Github:** opens the community builders' GitHub page in your browser.
- **Play Generals** and **Play Zero Hour:** start the community build of each game, or the original game when
  no community build is installed.

Close the game before you install or uninstall.

### Games not installed through Steam

Install and update work the same way. Uninstall still removes the community files, but two of them replace
original files of the same name (`DebugWindow.dll` and `ParticleEditor.dll`), and only Steam can put those back.
You will need to restore them from your own copy of the game.

## What it does on your computer

- Reads the release list from GitHub, and downloads the release you choose. Every download is checked against
  the size and SHA-256 hash GitHub reports before it is installed.
- Writes only the files that are in the release zip into the game folder.
- Keeps its settings in `%AppData%\AutoUpdateGenerals` and its downloads and a list of installed files in
  `%LocalAppData%\AutoUpdateGenerals`.
- Checks this app's own GitHub releases once at startup, and keeps a downloaded update of itself in
  `%LocalAppData%\AutoUpdateGenerals\app-update`.
- Sends nothing about you anywhere.

## Building from source

You need the .NET SDK, version 10 or newer.

```powershell
dotnet build
dotnet test
dotnet run --project AutoUpdateGenerals.App
```

To make the single exe:

```powershell
dotnet publish AutoUpdateGenerals.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=embedded -o publish/standalone
```

### Making a release

Raise `<Version>` in `AutoUpdateGenerals.App.csproj`, publish the single exe with the command above, tag the
release `v<Version>` (for example `v1.2.0`) and attach the exe as `AutoUpdateGenerals.App.exe`. Running copies
offer that release as an update.

How the app behaves is described in [docs/design.md](docs/design.md).

## License

[MIT](LICENSE). The community builds this app downloads are a separate project with their own license.

This project is not affiliated with Electronic Arts or with TheSuperHackers. Command & Conquer is a trademark of
Electronic Arts Inc.
