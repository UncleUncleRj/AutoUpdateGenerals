namespace AutoUpdateGenerals.Core;

public static class InstallDetector
{
    /// <summary>Works out what is installed in a game folder. Never throws.</summary>
    public static InstalledBuild Detect(string? folder, GameDefinition game)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                return new InstalledBuild(InstallKind.NotDetected);

            if (!File.Exists(Path.Combine(folder, game.MarkerFile)))
            {
                return File.Exists(Path.Combine(folder, game.Other.MarkerFile))
                    ? new InstalledBuild(InstallKind.NotDetected, null, game.Other.Kind)
                    : new InstalledBuild(InstallKind.NotDetected);
            }

            string exe = Path.Combine(folder, game.CommunityExe);
            if (!File.Exists(exe)) return new InstalledBuild(InstallKind.Vanilla);

            var commit = ReadCommit(exe);
            return commit is null
                ? new InstalledBuild(InstallKind.Unknown)
                : new InstalledBuild(InstallKind.Community, commit);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new InstalledBuild(InstallKind.NotDetected);
        }
    }

    static EmbeddedCommit? ReadCommit(string exe)
    {
        try
        {
            using var stream = new FileStream(exe, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return CommitScanner.Find(bytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
