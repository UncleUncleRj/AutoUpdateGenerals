namespace AutoUpdateGenerals.Core;

/// <summary>Removes the community files from a game folder. Only known community names are ever deleted.</summary>
public sealed class Uninstaller(InstalledFilesStore recorded)
{
    private const string CannotWrite =
        "Cannot write to the game folder. Run the app as administrator or choose a folder you can write to.";

    /// <summary>Returns the names it deleted.</summary>
    public IReadOnlyList<string> Uninstall(string gameFolder, GameDefinition game)
    {
        if (!Directory.Exists(gameFolder))
            throw new InstallException("The game folder no longer exists.");

        try
        {
            string exePath = Path.Combine(gameFolder, game.CommunityExe);
            if (File.Exists(exePath)) EnsureNotInUse(exePath);

            var candidates = CommunityFiles.KnownFor(game.Kind)
                .Concat(recorded.Get(gameFolder))
                .Where(n => SafeFileName.IsPlain(n) && !RetailFiles.IsRetail(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => string.Equals(n, game.CommunityExe, StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ToList();

            var deleted = new List<string>();
            foreach (var name in candidates)
            {
                if (DeleteIfExists(gameFolder, name)) deleted.Add(name);
                DeleteIfExists(gameFolder, name + ".tmp");
            }

            ForgetNames(gameFolder);
            return deleted;
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InstallException(CannotWrite, ex);
        }
        catch (IOException ex)
        {
            throw new InstallException("Uninstall failed: " + ex.Message, ex);
        }
    }

    /// <summary>Leftover recorded names are harmless, so failing to clear them must not fail an uninstall that is done.</summary>
    void ForgetNames(string gameFolder)
    {
        try { recorded.Clear(gameFolder); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static void EnsureNotInUse(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReadOnly) != 0)
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        try
        {
            using var _ = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
        }
        catch (IOException)
        {
            Restore(path, attributes);
            throw new InstallException("Close the game and try again.");
        }
        catch (UnauthorizedAccessException ex)
        {
            Restore(path, attributes);
            throw new InstallException(CannotWrite, ex);
        }
    }

    static void Restore(string path, FileAttributes attributes)
    {
        try { File.SetAttributes(path, attributes); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Deletes the file only if it resolves to exactly gameFolder\name.</summary>
    static bool DeleteIfExists(string gameFolder, string name)
    {
        string full = Path.GetFullPath(Path.Combine(gameFolder, name));
        string folderFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameFolder));
        string? directory = Path.GetDirectoryName(full);
        if (directory is null
            || !string.Equals(Path.TrimEndingDirectorySeparator(directory), folderFull, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFileName(full), name, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!File.Exists(full)) return false;
        File.SetAttributes(full, FileAttributes.Normal);
        File.Delete(full);
        return true;
    }
}
