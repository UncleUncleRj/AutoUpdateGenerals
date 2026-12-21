using System.IO.Compression;

namespace AutoUpdateGenerals.Core;

/// <summary>Unpacks a verified release zip into a game folder, never touching retail files.</summary>
public sealed class Installer(string? tempRoot = null)
{
    private const int BufferSize = 81920;
    private const string AdminMessage = "Cannot write to the game folder. Run the app as administrator or choose a folder you can write to.";
    private readonly string _tempRoot = tempRoot ?? Path.Combine(Path.GetTempPath(), "AutoUpdateGenerals");

    public async Task<IReadOnlyList<string>> InstallAsync(
        string zipPath, ReleaseAsset asset, string gameFolder, GameDefinition game, IProgress<OperationProgress>? progress)
    {
        if (!Directory.Exists(gameFolder))
        {
            throw new InstallException("The game folder no longer exists.");
        }

        if (!await DownloadStore.MatchesAsync(zipPath, asset))
        {
            File.Delete(zipPath);
            throw new InstallException("The downloaded file was damaged and has been removed. Download it again.");
        }

        string tempFolder = Path.Combine(_tempRoot, Guid.NewGuid().ToString("N"));
        try
        {
            using var archive = OpenArchive(zipPath);
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archive.Entries)
            {
                string name = FlatName(entry.FullName);
                if (name.Length == 0)
                {
                    continue;
                }

                if (!SafeFileName.IsPlain(name))
                {
                    throw NotAllowed(name);
                }

                if (RetailFiles.IsRetail(name))
                {
                    throw new InstallException($"The release contains a retail game file ({name}). Nothing was installed.");
                }

                entries[name] = entry;
            }

            string communityExe = Path.Combine(gameFolder, game.CommunityExe);
            string fullGame = Path.GetFullPath(gameFolder);
            string fullTemp = Path.GetFullPath(tempFolder);
            foreach (string name in entries.Keys)
            {
                RequireDirectlyIn(fullGame, name);
                RequireDirectlyIn(fullTemp, name);
            }

            if (File.Exists(communityExe))
            {
                EnsureNotRunning(communityExe);
            }

            Directory.CreateDirectory(tempFolder);
            long total = entries.Values.Sum(e => e.Length);
            long done = 0;
            void Report() => progress?.Report(new OperationProgress(OperationPhase.Installing, total == 0 ? 0 : (double)done / total));

            foreach (var (name, entry) in entries)
            {
                await using var input = entry.Open();
                await using var output = new FileStream(Path.Combine(tempFolder, name), FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
                await CopyAsync(input, output, n => { done += n; Report(); });
            }

            // The community exe goes last: if an earlier file fails, the old exe still matches the files beside it.
            var order = entries.Keys
                .OrderBy(n => string.Equals(n, game.CommunityExe, StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ToList();
            foreach (string name in order)
            {
                string target = Path.Combine(gameFolder, name);
                string staging = target + ".tmp";
                if (File.Exists(staging))
                {
                    File.SetAttributes(staging, FileAttributes.Normal);
                    File.Delete(staging);
                }

                if (File.Exists(target))
                {
                    File.SetAttributes(target, FileAttributes.Normal);
                }

                File.Copy(Path.Combine(tempFolder, name), staging);
                File.Move(staging, target, overwrite: true);
            }

            progress?.Report(new OperationProgress(OperationPhase.Installing, 1.0));
            return order;
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InstallException(AdminMessage, ex);
        }
        catch (IOException ex)
        {
            throw new InstallException($"Install failed: {ex.Message}", ex);
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempFolder))
                {
                    Directory.Delete(tempFolder, true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static string FlatName(string entryName)
    {
        int cut = entryName.LastIndexOfAny(['/', '\\']);
        return cut < 0 ? entryName : entryName[(cut + 1)..];
    }

    private static InstallException NotAllowed(string name) =>
        new($"The release contains a file name that is not allowed ({name}). Nothing was installed.");

    private static void RequireDirectlyIn(string fullFolder, string name)
    {
        string full = Path.GetFullPath(Path.Combine(fullFolder, name));
        string? dir = Path.GetDirectoryName(full);
        if (dir is null
            || !string.Equals(Path.TrimEndingDirectorySeparator(dir), Path.TrimEndingDirectorySeparator(fullFolder), StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFileName(full), name, StringComparison.OrdinalIgnoreCase))
        {
            throw NotAllowed(name);
        }
    }

    private static ZipArchive OpenArchive(string zipPath)
    {
        try
        {
            return ZipFile.OpenRead(zipPath);
        }
        catch (InvalidDataException ex)
        {
            throw new InstallException("The release file could not be opened. Nothing was installed.", ex);
        }
    }

    private static void EnsureNotRunning(string exe)
    {
        var attributes = File.GetAttributes(exe);
        if ((attributes & FileAttributes.ReadOnly) != 0)
        {
            File.SetAttributes(exe, attributes & ~FileAttributes.ReadOnly);
        }

        try
        {
            using var stream = new FileStream(exe, FileMode.Open, FileAccess.Write, FileShare.None);
        }
        catch (IOException)
        {
            RestoreAttributes(exe, attributes);
            throw new InstallException("Close the game and try again.");
        }
        catch (UnauthorizedAccessException)
        {
            RestoreAttributes(exe, attributes);
            throw;
        }
    }

    private static void RestoreAttributes(string path, FileAttributes attributes)
    {
        try
        {
            File.SetAttributes(path, attributes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static async Task CopyAsync(Stream input, Stream output, Action<int> copied)
    {
        byte[] buffer = new byte[BufferSize];
        int read;
        while ((read = await input.ReadAsync(buffer)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read));
            copied(read);
        }
    }
}
