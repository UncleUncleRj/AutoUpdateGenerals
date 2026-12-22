using System.Net;
using System.Security.Cryptography;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class AppUpdaterTests
{
    private static readonly byte[] ExeBytes = [4, 4, 4, 4, 4, 4];
    private static readonly string Digest = "sha256:" + Convert.ToHexString(SHA256.HashData(ExeBytes));

    private static StubHandler Serving(bool failLatest = false) => new(request =>
    {
        if (request.RequestUri!.ToString() == AppUpdateClient.LatestReleaseUrl)
        {
            if (failLatest)
            {
                throw new HttpRequestException("offline");
            }

            string json = $$"""
                {"tag_name":"v1.1.0","draft":false,"prerelease":false,
                 "assets":[{"name":"AutoUpdateGenerals.App.exe","size":{{ExeBytes.Length}},"digest":"{{Digest}}",
                 "browser_download_url":"https://example.test/AutoUpdateGenerals.App.exe"}]}
                """;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
        }

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(ExeBytes) };
    });

    private static AppUpdater Updater(StubHandler stub, string updateFolder, string? exePath)
    {
        var http = new HttpClient(stub);
        return new AppUpdater(new AppUpdateClient(http), new Downloader(http, new DownloadStore(updateFolder)),
            updateFolder, new Version(1, 0, 0), exePath);
    }

    [Fact]
    public async Task Check_offers_a_newer_release_to_a_published_exe()
    {
        using var folder = new TestFolder();
        string exe = folder.Touch(@"app\AutoUpdateGenerals.App.exe");

        var release = await Updater(Serving(), Path.Combine(folder.Path, "u"), exe).CheckAsync(CancellationToken.None);

        Assert.Equal("v1.1.0", release?.Tag);
    }

    [Fact]
    public async Task Check_offers_nothing_to_a_source_build()
    {
        using var folder = new TestFolder();
        string exe = folder.Touch(@"app\AutoUpdateGenerals.App.exe");
        folder.Touch(@"app\AutoUpdateGenerals.App.dll");

        Assert.Null(await Updater(Serving(), Path.Combine(folder.Path, "u"), exe).CheckAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Check_swallows_network_failure()
    {
        using var folder = new TestFolder();
        string exe = folder.Touch(@"app\AutoUpdateGenerals.App.exe");

        Assert.Null(await Updater(Serving(failLatest: true), Path.Combine(folder.Path, "u"), exe).CheckAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Download_lands_under_the_update_folder()
    {
        using var folder = new TestFolder();
        string exe = folder.Touch(@"app\AutoUpdateGenerals.App.exe");
        string updates = Path.Combine(folder.Path, "u");
        var updater = Updater(Serving(), updates, exe);
        var release = await updater.CheckAsync(CancellationToken.None);

        string path = await updater.DownloadAsync(release!, null, CancellationToken.None);

        Assert.Equal(Path.Combine(updates, "v1.1.0", "AutoUpdateGenerals.App.exe"), path);
        Assert.Equal(ExeBytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void CleanUp_removes_parts_and_updates_not_newer_than_running()
    {
        using var folder = new TestFolder();
        string updates = Path.Combine(folder.Path, "u");
        folder.Touch(@"u\v1.0.0\AutoUpdateGenerals.App.exe");
        folder.Touch(@"u\v0.9.0\AutoUpdateGenerals.App.exe");
        folder.Touch(@"u\junk\file.txt");
        folder.Touch(@"u\v1.1.0\AutoUpdateGenerals.App.exe.part");
        folder.Touch(@"u\v1.1.0\AutoUpdateGenerals.App.exe");

        Updater(Serving(), updates, null).CleanUpDownloads();

        Assert.Equal([Path.Combine(updates, "v1.1.0", "AutoUpdateGenerals.App.exe")],
                     Directory.EnumerateFiles(updates, "*", SearchOption.AllDirectories));
    }
}
