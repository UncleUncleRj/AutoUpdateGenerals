using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class LiveSmokeTests
{
    [LiveFact]
    public async Task Installs_the_newest_Generals_release_into_a_temp_folder()
    {
        using var folder = new TestFolder();
        folder.Touch("INI.big");
        using var work = new TestFolder();
        var opened = new List<string>();

        using var http = new HttpClient();
        var client = new GitHubClient(http);
        var store = new DownloadStore(Path.Combine(work.Path, "downloads"));
        var recorded = new InstalledFilesStore(Path.Combine(work.Path, "installed.json"));
        var service = new UpdateService(
            client, new Downloader(http, store), store,
            new Installer(Path.Combine(work.Path, "temp")), recorded,
            new Uninstaller(recorded), new SteamIntegrity(opened.Add));

        var newest = UpdateRules.ForGame(await client.GetReleasesAsync(), GameKind.Generals)[0];
        var outcome = await service.ReinstallAsync(newest, GameDefinition.Generals, folder.Path, null, default);

        Assert.True(outcome.Verified,
            $"tag={newest.Tag} releaseHash={newest.CommitHash} kind={outcome.Detected.Kind} embedded={outcome.Detected.Commit?.Hash}");
        Assert.Equal(newest.CommitHash, outcome.Detected.Commit!.Hash);
        Assert.True(File.Exists(Path.Combine(folder.Path, "generalsv.exe")));
        Assert.Empty(opened);
    }
}
