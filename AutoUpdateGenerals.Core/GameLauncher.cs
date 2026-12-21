namespace AutoUpdateGenerals.Core;

/// <summary>Works out what the Play button starts. Starts nothing itself.</summary>
public static class GameLauncher
{
    public static PlayTarget? TargetFor(InstalledBuild installed, string? gameFolder, GameDefinition game)
    {
        if (string.IsNullOrWhiteSpace(gameFolder)) return null;

        switch (installed.Kind)
        {
            case InstallKind.Community:
            case InstallKind.Unknown:
                return new PlayTarget(Path.Combine(gameFolder, game.CommunityExe), gameFolder);
            case InstallKind.Vanilla:
                string? appId = SteamIntegrity.FindAppId(gameFolder);
                return appId is not null
                    ? new PlayTarget("steam://rungameid/" + appId, null)
                    : new PlayTarget(Path.Combine(gameFolder, "Generals.exe"), gameFolder);
            default:
                return null;
        }
    }
}
