namespace AutoUpdateGenerals.Core;

/// <summary>Every decision and text of the app's own update strip.</summary>
public static class AppUpdateRules
{
    public const string ButtonText = "Apply & Restart";

    public static AppRelease? Offer(AppRelease? latest, Version running, bool isPublishedExe) =>
        latest is not null && isPublishedExe && AppVersion.IsNewer(latest.Version, running) ? latest : null;

    /// <summary>True for the single published exe; false for a build run from the source tree. Touches the disk.</summary>
    public static bool IsPublishedExe(string? exePath)
    {
        if (exePath is null)
        {
            return false;
        }

        if (string.Equals(Path.GetFileName(exePath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var folder = Path.GetDirectoryName(exePath);
        return folder is not null && !File.Exists(Path.Combine(folder, "AutoUpdateGenerals.App.dll"));
    }

    public static string StatusText(AppUpdateState state, Version version, string? error)
    {
        var v = AppVersion.Display(version);
        return state switch
        {
            AppUpdateState.Downloading or AppUpdateState.WaitingToApply => $"Downloading Auto Updater version {v}",
            AppUpdateState.Ready => $"Auto Updater version {v} is ready",
            AppUpdateState.Applying => "Restarting Auto Updater…",
            AppUpdateState.DownloadFailed => $"Auto Updater version {v} could not be downloaded. Restart the app to try again.",
            AppUpdateState.ApplyFailed => error ?? "",
            _ => "",
        };
    }

    public static bool IsAlarm(AppUpdateState s) => s is AppUpdateState.DownloadFailed or AppUpdateState.ApplyFailed;

    public static bool ShowsGauge(AppUpdateState s) => s != AppUpdateState.Hidden && s != AppUpdateState.DownloadFailed;

    public static bool ShowsSpinner(AppUpdateState s) => s is AppUpdateState.WaitingToApply or AppUpdateState.Applying;

    public static bool CanPressApply(AppUpdateState s) =>
        s is AppUpdateState.Downloading or AppUpdateState.Ready or AppUpdateState.ApplyFailed;
}
