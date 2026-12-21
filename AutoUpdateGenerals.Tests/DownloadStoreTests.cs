using System.Security.Cryptography;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class DownloadStoreTests
{
    private static ReleaseAsset Asset(byte[] bytes) => new(
        "generals-t1.zip", bytes.Length,
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
        new Uri("https://example.test/generals-t1.zip"));

    [Fact]
    public void Paths_follow_the_layout()
    {
        var store = new DownloadStore(@"C:\root");
        var asset = Asset(new byte[3]);

        Assert.Equal(@"C:\root\t1\generals-t1.zip", store.ZipPath("t1", asset));
        Assert.Equal(@"C:\root\t1\generals-t1.zip.part", store.PartPath("t1", asset));
    }

    [Fact]
    public void HasZip_requires_the_exact_size()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        var asset = Asset(new byte[10]);

        Assert.False(store.HasZip("t1", asset));

        folder.Write(@"t1\generals-t1.zip", new byte[9]);
        Assert.False(store.HasZip("t1", asset));

        folder.Write(@"t1\generals-t1.zip", new byte[10]);
        Assert.True(store.HasZip("t1", asset));

        folder.Write(@"t1\generals-t1.zip", new byte[11]);
        Assert.False(store.HasZip("t1", asset));
    }

    [Fact]
    public void Delete_removes_the_zip_and_its_empty_tag_folder()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        var asset = Asset(new byte[4]);
        folder.Write(@"t1\generals-t1.zip", new byte[4]);

        store.Delete("t1", asset);

        Assert.False(File.Exists(store.ZipPath("t1", asset)));
        Assert.False(Directory.Exists(Path.Combine(folder.Path, "t1")));

        // Deleting something that is not there is harmless.
        store.Delete("t1", asset);
    }

    [Fact]
    public void Delete_keeps_a_tag_folder_that_still_has_files()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        var asset = Asset(new byte[4]);
        folder.Write(@"t1\generals-t1.zip", new byte[4]);
        folder.Write(@"t1\zerohour-t1.zip", new byte[4]);

        store.Delete("t1", asset);

        Assert.True(File.Exists(Path.Combine(folder.Path, "t1", "zerohour-t1.zip")));
    }

    [Fact]
    public void DeletePartFiles_removes_only_part_files()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        string zip = folder.Write(@"t1\generals-t1.zip", new byte[4]);
        string part1 = folder.Write(@"t1\zerohour-t1.zip.part", new byte[4]);
        string part2 = folder.Write(@"t2\generals-t2.zip.part", new byte[4]);

        store.DeletePartFiles();

        Assert.True(File.Exists(zip));
        Assert.False(File.Exists(part1));
        Assert.False(File.Exists(part2));

        var missing = new DownloadStore(Path.Combine(folder.Path, "does-not-exist"));
        missing.DeletePartFiles();
    }

    [Fact]
    public async Task MatchesAsync_checks_size_and_hash()
    {
        using var folder = new TestFolder();
        byte[] bytes = [1, 2, 3, 4, 5];
        var asset = Asset(bytes);
        string path = folder.Write("a.zip", bytes);

        Assert.True(await DownloadStore.MatchesAsync(path, asset));

        Assert.False(await DownloadStore.MatchesAsync(path, asset with { Size = bytes.Length + 1 }));
        Assert.False(await DownloadStore.MatchesAsync(path, asset with { Sha256 = new string('0', 64) }));

        string other = folder.Write("b.zip", [9, 9, 9, 9, 9]);
        Assert.False(await DownloadStore.MatchesAsync(other, asset));

        Assert.False(await DownloadStore.MatchesAsync(Path.Combine(folder.Path, "missing.zip"), asset));
    }
}
