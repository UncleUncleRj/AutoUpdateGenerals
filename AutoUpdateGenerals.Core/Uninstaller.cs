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
            if (File.Exists(exePath) && IsInUse(exePath))
                throw new InstallException("Close the game and try again.");

            var candidates = CommunityFiles.KnownFor(game.Kind)
                .Concat(recorded.Get(gameFolder))
                .Where(n => !string.IsNullOrWhiteSpace(n)
                    && Path.GetFileName(n) == n
                    && !RetailFiles.IsRetail(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => string.Equals(n, game.CommunityExe, StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ToList();

            var deleted = new List<string>();
            foreach (var name in candidates)
            {
                if (DeleteIfExists(Path.Combine(gameFolder, name))) deleted.Add(name);
                DeleteIfExists(Path.Combine(gameFolder, name + ".tmp"));
            }

            recorded.Clear(gameFolder);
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

    static bool IsInUse(string path)
    {
        try
        {
            bool readOnly = (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;
            using var _ = new FileStream(path, FileMode.Open,
                readOnly ? FileAccess.Read : FileAccess.Write, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    static bool DeleteIfExists(string path)
    {
        if (!File.Exists(path)) return false;
        File.SetAttributes(path, FileAttributes.Normal);
        File.Delete(path);
        return true;
    }
}
