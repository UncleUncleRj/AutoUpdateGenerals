namespace AutoUpdateGenerals.Core;

/// <summary>Replaces the running exe with a verified download. A running exe can be renamed but not overwritten.</summary>
public static class ExeSwapper
{
    private const string FolderMessage =
        "Auto Updater could not be updated: its folder cannot be written. " +
        "Move the app to a folder you can write to, or download the new version from GitHub.";

    private const string MismatchMessage =
        "Auto Updater could not be updated: the download did not match what GitHub reported.";

    public static string OldPath(string exePath) => exePath + ".old";

    /// <summary>
    /// Checks the download again, renames the exe to <c>.old</c> and copies the download to the exe's path.
    /// If the copy fails the exe is put back. <paramref name="copy"/> replaces <see cref="File.Copy(string, string)"/>.
    /// </summary>
    public static async Task SwapAsync(
        string downloadedPath, ReleaseAsset asset, string exePath, Action<string, string>? copy = null)
    {
        bool matches;
        try
        {
            matches = await DownloadStore.MatchesAsync(downloadedPath, asset);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw Wrap(e);
        }

        if (!matches)
        {
            throw new AppUpdateException(MismatchMessage);
        }

        string oldPath = OldPath(exePath);
        copy ??= (source, target) => File.Copy(source, target);
        try
        {
            File.Delete(oldPath);
            File.Move(exePath, oldPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw Wrap(e);
        }

        try
        {
            copy(downloadedPath, exePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Restore(exePath, oldPath);
            throw Wrap(e);
        }
    }

    /// <summary>Deletes the <c>.old</c> exe, retrying while the old process exits. True when it is gone.</summary>
    public static async Task<bool> CleanUpOldAsync(string exePath, TimeSpan patience, CancellationToken ct = default)
    {
        string oldPath = OldPath(exePath);
        var deadline = DateTime.UtcNow + patience;
        while (true)
        {
            try
            {
                File.Delete(oldPath);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }

            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            try
            {
                await Task.Delay(250, ct);
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }
    }

    private static void Restore(string exePath, string oldPath)
    {
        try
        {
            File.Delete(exePath);
            File.Move(oldPath, exePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static AppUpdateException Wrap(Exception e) => e is UnauthorizedAccessException
        ? new AppUpdateException(FolderMessage, e)
        : new AppUpdateException("Auto Updater could not be updated: " + e.Message, e);
}
