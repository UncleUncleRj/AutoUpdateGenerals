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

    /// <summary>How soon after the first click a second click is taken as part of a double-click, not as the confirmation.</summary>
    public static readonly TimeSpan ConfirmDelay = TimeSpan.FromMilliseconds(400);

    public static bool IsConfirmingClick(TimeSpan sinceFirstClick) => sinceFirstClick >= ConfirmDelay;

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
        Freshness.NoReleases => "No releases found.",
        _ => "",
    };

    public const string ReadyToInstallText = "Ready to install";

    /// <summary>True while "Ready to install" is true of the selected release: its zip is the one downloaded and is still on disk.</summary>
    public static bool ShowsReadyToInstall(string? readyTag, string? selectedTag, ActionKind action) =>
        readyTag is not null && readyTag == selectedTag && action == ActionKind.Install;

    /// <summary>
    /// Which release tag to select after the list changed. The newest on first load and whenever the newest tag
    /// differs from the previous list's newest; otherwise the selected tag if it is still listed; otherwise the newest.
    /// </summary>
    public static string? ChooseTag(IReadOnlyList<string> tags, IReadOnlyList<string> previousTags, string? selectedTag)
    {
        string? newest = tags.FirstOrDefault();
        string? previousNewest = previousTags.FirstOrDefault();
        if (previousNewest is null || previousNewest != newest)
        {
            return newest;
        }

        return selectedTag is not null && tags.Contains(selectedTag) ? selectedTag : newest;
    }

    /// <summary>The whole percent of a progress fraction, kept within 0 to 100.</summary>
    public static int ProgressPercent(double fraction) => Math.Clamp((int)(fraction * 100), 0, 100);

    public static string ProgressText(OperationProgress progress) =>
        (progress.Phase == OperationPhase.Downloading ? "Downloading " : "Installing ")
        + ProgressPercent(progress.Fraction) + "%";

    /// <summary>The status after an install. <paramref name="freshness"/> is how the detected build now compares with the newest release.</summary>
    public static (string Text, bool IsError) InstallStatus(InstallOutcome outcome, Freshness freshness) =>
        outcome.Verified
            ? (StatusText(outcome.Detected, freshness), false)
            : ("Install could not be verified", true);

    public static (string Text, bool IsError) UninstallStatus(UninstallOutcome outcome)
    {
        if (!outcome.Verified) return ("Uninstall could not be verified", true);

        return outcome.Steam switch
        {
            SteamCheck.Started => ("Please wait for Steam to finish verifying files", false),
            SteamCheck.Failed => ("Removed, but Steam could not be started. Verify the game files in Steam yourself.", true),
            _ => ("The mod has been removed, you will need to reinstall Vanilla files manually.", false),
        };
    }
}
