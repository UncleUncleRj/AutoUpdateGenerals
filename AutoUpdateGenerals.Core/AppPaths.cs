namespace AutoUpdateGenerals.Core;

public static class AppPaths
{
    public static string DefaultSettingsFile { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoUpdateGenerals", "settings.json");

    public static string DownloadsFolder { get; } = Path.Combine(LocalRoot(), "downloads");

    public static string AppUpdateFolder { get; } = Path.Combine(LocalRoot(), "app-update");

    public static string InstalledFilesFile { get; } = Path.Combine(LocalRoot(), "installed-files.json");

    private static string LocalRoot() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoUpdateGenerals");
}
