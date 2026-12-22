# Generals Auto-Updater

Fans of Command & Conquer: Generals and Zero Hour, a group called
[TheSuperHackers](https://github.com/TheSuperHackers/GeneralsGameCode/releases), put out an improved version
of both games every week. This app keeps your games on the newest one with a click.

It adds the new files next to the original game, so the original still works.

## Get it

Download `AutoUpdateGenerals.App.exe` from the [Releases page](../../releases) and run it. Nothing to install.
Works on 64-bit Windows 10 and 11.

Windows may warn you the first time because the app isn't signed. Click **More info**, then **Run anyway**.

## Use it

There's one row for each game.

- **Download**, then **Install**: gets the version picked in the list. "New Version Available!" means you're behind.
- **Re-install**: puts the same version on again.
- **Uninstall**: removes the fan version, and Steam puts the original files back. Click twice to confirm.
- **Play Generals** / **Play Zero Hour**: starts the game.
- **Browse…**: only needed if the app didn't find your game folder.

Close the game before installing or uninstalling.

The app updates itself too. When a new version is out, a bar shows up at the top right. When it's done
downloading, click **Apply & Restart**.

Not using Steam? Everything works, except that after uninstalling you'll need to copy back `DebugWindow.dll`
and `ParticleEditor.dll` from your own copy of the game.

## Start it from Steam

You can add the app to Steam and use it as your launcher:

1. Put `AutoUpdateGenerals.App.exe` in a folder you can write to, for example your Generals game folder.
2. In Steam: **Games** > **Add a Non-Steam Game to My Library…** > **Browse…**, pick the exe, then
   **Add Selected Programs**.
3. Optional: right-click it in your library, choose **Properties…** and give it a name, like
   `C&C Generals: Super Hackers Edition`.

If the app ever says "its folder cannot be written", move the exe somewhere in your user folder and add that
copy to Steam instead.

## Is it safe?

- It only downloads from GitHub, and checks every download before using it.
- It only writes the files that come in the download.
- It doesn't send anything about you anywhere.

## For developers

You need the .NET SDK 10 or newer: `dotnet build`, `dotnet test`, `dotnet run --project AutoUpdateGenerals.App`.
To make the single exe:

```powershell
dotnet publish AutoUpdateGenerals.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=embedded -o publish/standalone
```

To release: raise `<Version>` in `AutoUpdateGenerals.App.csproj`, publish, tag the release `v<Version>` and attach
the exe as `AutoUpdateGenerals.App.exe`. The design is in [docs/design.md](docs/design.md).

## License

[MIT](LICENSE). The game builds it downloads are TheSuperHackers' own project with their own license. This app
isn't made by Electronic Arts or TheSuperHackers. Command & Conquer is a trademark of Electronic Arts Inc.
