namespace AutoUpdateGenerals.Core;

public static class UpdateRules
{
    public static IReadOnlyList<Release> ForGame(IReadOnlyList<Release> releases, GameKind kind) =>
        releases.Where(r => r.AssetFor(kind) is not null).ToList();

    public static bool IsInstalled(InstalledBuild installed, Release release) =>
        installed.Kind == InstallKind.Community
        && installed.Commit?.Hash is { } a
        && release.CommitHash is { } b
        && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public static Freshness Compare(InstalledBuild installed, Release? newest)
    {
        if (installed.Kind == InstallKind.NotDetected) return Freshness.NotDetected;
        if (newest is null) return Freshness.NoReleases;
        if (installed.Kind != InstallKind.Community || installed.Commit is null) return Freshness.NewerAvailable;
        if (IsInstalled(installed, newest)) return Freshness.UpToDate;

        var installedTime = installed.Commit.CommitTime;
        if (newest.CommitHash is null && installedTime == newest.CommitTime) return Freshness.UpToDate;
        return installedTime > newest.CommitTime ? Freshness.NewerThanLatest : Freshness.NewerAvailable;
    }

    public static string InstalledLabel(InstalledBuild installed, IReadOnlyList<Release> releases)
    {
        switch (installed.Kind)
        {
            case InstallKind.NotDetected: return "Not Detected";
            case InstallKind.Vanilla: return "Vanilla";
            case InstallKind.Community when installed.Commit is { } commit:
                var match = releases.FirstOrDefault(r => IsInstalled(installed, r));
                if (match is not null) return match.Tag;
                var shortHash = commit.Hash.Length > 7 ? commit.Hash[..7] : commit.Hash;
                return $"{shortHash} ({commit.CommitTime:yyyy-MM-dd})";
            default: return "Unknown build";
        }
    }

    public static ActionKind ActionFor(InstalledBuild installed, Release? selected, bool zipOnDisk)
    {
        if (selected is null || installed.Kind == InstallKind.NotDetected) return ActionKind.None;
        if (IsInstalled(installed, selected)) return ActionKind.Reinstall;
        return zipOnDisk ? ActionKind.Install : ActionKind.Download;
    }

    public static string ButtonText(ActionKind action) => action switch
    {
        ActionKind.Install => "Install",
        ActionKind.Reinstall => "Re-install",
        _ => "Download",
    };

    public static string UninstallButtonText(int? secondsLeft) =>
        secondsLeft is { } s ? $"Confirm? {s}..." : "Uninstall";

    public static bool CanUninstall(InstalledBuild installed) =>
        installed.Kind is InstallKind.Community or InstallKind.Unknown;

    public static string StatusText(InstalledBuild installed, Freshness freshness) => freshness switch
    {
        Freshness.NotDetected => installed.OtherGameFound switch
        {
            GameKind.ZeroHour => "This is a Zero Hour folder",
            GameKind.Generals => "This is a Generals folder",
            _ => "No game found",
        },
        Freshness.UpToDate => "Up to date",
        Freshness.NewerThanLatest => "Newer than latest release",
        _ => "",
    };
}
