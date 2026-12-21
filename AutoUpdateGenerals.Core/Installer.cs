using System.IO.Compression;

namespace AutoUpdateGenerals.Core;

/// <summary>Unpacks a verified release zip into a game folder, never touching retail files.</summary>
public sealed class Installer
{
    private const int BufferSize = 81920;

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

        string tempFolder = Path.Combine(Path.GetTempPath(), "AutoUpdateGenerals", Guid.NewGuid().ToString("N"));
        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archive.Entries)
            {
                string name = FlatName(entry.FullName);
                if (name.Length == 0)
                {
                    continue;
                }

                if (RetailFiles.IsRetail(name))
                {
                    throw new InstallException($"The release contains a retail game file ({name}). Nothing was installed.");
                }

                entries[name] = entry;
            }

            string communityExe = Path.Combine(gameFolder, game.CommunityExe);
            if (File.Exists(communityExe) && !CanWrite(communityExe))
            {
                throw new InstallException("Close the game and try again.");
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

            foreach (string name in entries.Keys)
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
            return [.. entries.Keys];
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InstallException("Cannot write to the game folder. Run the app as administrator or choose a folder you can write to.", ex);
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

    private static bool CanWrite(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            // A read-only file is replaced later after its attribute is cleared; only a sharing violation means "running".
            return (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;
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
