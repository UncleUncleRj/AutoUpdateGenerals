using System.Security.Cryptography;

namespace AutoUpdateGenerals.Core;

/// <summary>Where downloaded release zips are kept: <c>&lt;root&gt;\&lt;tag&gt;\&lt;asset name&gt;</c>.</summary>
public sealed class DownloadStore(string rootFolder)
{
    private const string PartSuffix = ".part";

    public string ZipPath(string tag, ReleaseAsset asset) => Path.Combine(rootFolder, tag, asset.Name);

    public string PartPath(string tag, ReleaseAsset asset) => ZipPath(tag, asset) + PartSuffix;

    public bool HasZip(string tag, ReleaseAsset asset)
    {
        var info = new FileInfo(ZipPath(tag, asset));
        return info.Exists && info.Length == asset.Size;
    }

    public void Delete(string tag, ReleaseAsset asset)
    {
        string zip = ZipPath(tag, asset);
        string? folder = Path.GetDirectoryName(zip);
        if (folder is null || !Directory.Exists(folder))
        {
            return;
        }

        File.Delete(zip);
        if (!Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
        }
    }

    public void DeletePartFiles()
    {
        if (!Directory.Exists(rootFolder))
        {
            return;
        }

        foreach (string part in Directory.EnumerateFiles(rootFolder, "*" + PartSuffix, SearchOption.AllDirectories))
        {
            File.Delete(part);
        }
    }

    public static async Task<bool> MatchesAsync(string path, ReleaseAsset asset)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length != asset.Size)
        {
            return false;
        }

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        byte[] hash = await SHA256.HashDataAsync(stream);
        return string.Equals(Convert.ToHexString(hash), asset.Sha256, StringComparison.OrdinalIgnoreCase);
    }
}
