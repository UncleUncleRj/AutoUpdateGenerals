namespace AutoUpdateGenerals.Core;

/// <summary>
/// Checks for, downloads and applies a newer release of the app itself. <paramref name="downloader"/> must use a
/// <see cref="DownloadStore"/> rooted at <paramref name="updateFolder"/>.
/// </summary>
public sealed class AppUpdater(
    AppUpdateClient client, Downloader downloader, string updateFolder, Version running, string? exePath)
{
    public Version Running { get; } = running;

    public string? ExePath { get; } = exePath;

    /// <summary>The release to offer, or null. Never throws for network or JSON failures.</summary>
    public async Task<AppRelease?> CheckAsync(CancellationToken ct)
    {
        try
        {
            return AppUpdateRules.Offer(
                await client.GetLatestAsync(ct), Running, AppUpdateRules.IsPublishedExe(ExePath));
        }
        catch (GitHubException)
        {
            return null;
        }
    }

    public Task<string> DownloadAsync(AppRelease release, IProgress<OperationProgress>? progress, CancellationToken ct) =>
        downloader.DownloadAsync(release.Tag, release.Exe, progress, ct);

    public Task ApplyAsync(AppRelease release, string downloadedPath) =>
        ExeSwapper.SwapAsync(downloadedPath, release.Exe, ExePath!);

    /// <summary>Deletes partial downloads and downloaded updates that are not newer than the running version.</summary>
    public void CleanUpDownloads()
    {
        if (!Directory.Exists(updateFolder))
        {
            return;
        }

        Each(() => Directory.EnumerateFiles(updateFolder, "*.part", SearchOption.AllDirectories).ToList(), File.Delete);
        Each(() => Directory.EnumerateDirectories(updateFolder).ToList(), folder =>
        {
            if (!AppVersion.TryParseTag(Path.GetFileName(folder), out var version)
                || !AppVersion.IsNewer(version, Running))
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    private static void Each(Func<List<string>> list, Action<string> delete)
    {
        List<string> items;
        try
        {
            items = list();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var item in items)
        {
            try
            {
                delete(item);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
