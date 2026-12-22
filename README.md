# Generals Auto-Updater

This Auto-Updater installs the latest releases of the C&C: Generals / Zero Hour mod made by
[TheSuperHackers](https://github.com/TheSuperHackers/GeneralsGameCode/releases).

## Install

Download the .exe from [Releases](../../releases) and run it (see below to make it your Steam launcher).

If Windows warns you, click **More info**, then **Run anyway**.

## Use

- **Download**, then **Install**: installs the version picked in the list.
- **Re-install**: installs the same version again.
- **Uninstall**: removes the mod; Steam restores the original files. Click twice to confirm.
- **Play Generals** / **Play Zero Hour**: starts the game.
- **Browse…**: only if your game folder wasn't found.

Close the game before installing or uninstalling.

The app updates itself: when a new version is out, click **Apply & Restart** at the top right.

Not on Steam? After uninstalling, copy `DebugWindow.dll` and `ParticleEditor.dll` back from your own copy of the
game.

## Make it your Steam launcher

1. Put the .exe in a folder you can write to, like your Generals game folder.
2. In Steam: **Games** > **Add a Non-Steam Game to My Library…** > **Browse…** > pick the .exe >
   **Add Selected Programs**.
3. Optional: right-click it > **Properties…** > rename it, e.g. `C&C Generals: Super Hackers Edition`.

If it says "its folder cannot be written", move the .exe to your user folder and add that one instead.

## Safety

Downloads only from GitHub, checks every download, writes only the mod's files, sends nothing about you.

## Developers

.NET SDK 10+: `dotnet build`, `dotnet test`, `dotnet run --project AutoUpdateGenerals.App`. Single exe:

```powershell
dotnet publish AutoUpdateGenerals.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=embedded -o publish/standalone
```

Release: raise `<Version>` in `AutoUpdateGenerals.App.csproj`, publish, tag `v<Version>`, attach the exe as
`AutoUpdateGenerals.App.exe`. Design: [docs/design.md](docs/design.md).

## License

[MIT](LICENSE). The mod is TheSuperHackers' project, with its own license. Not affiliated with Electronic Arts or
TheSuperHackers. Command & Conquer is a trademark of Electronic Arts Inc.
