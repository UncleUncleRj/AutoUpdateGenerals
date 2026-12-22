using System.Security.Cryptography;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class ExeSwapperTests
{
    private static readonly byte[] OldBytes = [1, 1, 1, 1];
    private static readonly byte[] NewBytes = [9, 8, 7, 6, 5];

    private static ReleaseAsset Asset(byte[] bytes) => new(
        "AutoUpdateGenerals.App.exe", bytes.Length,
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), new Uri("https://example.test/x.exe"));

    private static (string exe, string download) Setup(TestFolder folder) =>
        (folder.Write("app.exe", OldBytes), folder.Write(@"dl\AutoUpdateGenerals.App.exe", NewBytes));

    [Fact]
    public async Task Swap_puts_new_exe_in_place_and_keeps_old_beside_it()
    {
        using var folder = new TestFolder();
        var (exe, download) = Setup(folder);

        await ExeSwapper.SwapAsync(download, Asset(NewBytes), exe);

        Assert.Equal(NewBytes, File.ReadAllBytes(exe));
        Assert.Equal(OldBytes, File.ReadAllBytes(ExeSwapper.OldPath(exe)));
        Assert.Equal(exe + ".old", ExeSwapper.OldPath(exe));
    }

    [Fact]
    public async Task Swap_replaces_a_stale_old_file()
    {
        using var folder = new TestFolder();
        var (exe, download) = Setup(folder);
        File.WriteAllBytes(ExeSwapper.OldPath(exe), [0, 0]);

        await ExeSwapper.SwapAsync(download, Asset(NewBytes), exe);

        Assert.Equal(OldBytes, File.ReadAllBytes(ExeSwapper.OldPath(exe)));
    }

    [Fact]
    public async Task Mismatched_download_is_refused_before_renaming()
    {
        using var folder = new TestFolder();
        var (exe, download) = Setup(folder);

        var e = await Assert.ThrowsAsync<AppUpdateException>(() =>
            ExeSwapper.SwapAsync(download, Asset([1, 2, 3, 4, 5]), exe));

        Assert.Equal("Auto Updater could not be updated: the download did not match what GitHub reported.", e.Message);
        Assert.Equal(OldBytes, File.ReadAllBytes(exe));
        Assert.False(File.Exists(ExeSwapper.OldPath(exe)));
    }

    [Fact]
    public async Task Swap_restores_the_exe_when_the_copy_fails()
    {
        using var folder = new TestFolder();
        var (exe, download) = Setup(folder);

        var e = await Assert.ThrowsAsync<AppUpdateException>(() =>
            ExeSwapper.SwapAsync(download, Asset(NewBytes), exe, (_, target) =>
            {
                File.WriteAllBytes(target, [5]);
                throw new IOException("disk full");
            }));

        Assert.Equal("Auto Updater could not be updated: disk full", e.Message);
        Assert.Equal(OldBytes, File.ReadAllBytes(exe));
        Assert.False(File.Exists(ExeSwapper.OldPath(exe)));
    }

    [Fact]
    public async Task Unwritable_folder_gives_the_folder_message()
    {
        using var folder = new TestFolder();
        var (exe, download) = Setup(folder);

        var e = await Assert.ThrowsAsync<AppUpdateException>(() =>
            ExeSwapper.SwapAsync(download, Asset(NewBytes), exe, (_, _) => throw new UnauthorizedAccessException()));

        Assert.Equal("Auto Updater could not be updated: its folder cannot be written. " +
                     "Move the app to a folder you can write to, or download the new version from GitHub.", e.Message);
        Assert.Equal(OldBytes, File.ReadAllBytes(exe));
    }

    [Fact]
    public async Task CleanUp_deletes_old_file()
    {
        using var folder = new TestFolder();
        var (exe, _) = Setup(folder);
        File.WriteAllBytes(ExeSwapper.OldPath(exe), OldBytes);

        Assert.True(await ExeSwapper.CleanUpOldAsync(exe, TimeSpan.FromSeconds(1)));
        Assert.False(File.Exists(ExeSwapper.OldPath(exe)));
    }

    [Fact]
    public async Task CleanUp_with_nothing_to_delete_is_true()
    {
        using var folder = new TestFolder();
        var (exe, _) = Setup(folder);

        Assert.True(await ExeSwapper.CleanUpOldAsync(exe, TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task CleanUp_gives_up_on_a_locked_file()
    {
        using var folder = new TestFolder();
        var (exe, _) = Setup(folder);
        string old = ExeSwapper.OldPath(exe);
        File.WriteAllBytes(old, OldBytes);
        using var held = new FileStream(old, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.False(await ExeSwapper.CleanUpOldAsync(exe, TimeSpan.FromMilliseconds(600)));
    }
}
