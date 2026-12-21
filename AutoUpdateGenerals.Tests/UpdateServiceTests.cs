using System.Net;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class UpdateServiceTests
{
    const string Tag = "t1";
    static readonly GameDefinition G = GameDefinition.Generals;
    static readonly string H = TestGame.NewHash;

    sealed class Rig : IDisposable
    {
        readonly List<IDisposable> _folders = [];
        public TestFolder Game { get; }
        public StubHandler Stub { get; }
        public DownloadStore Store { get; }
        public InstalledFilesStore Recorded { get; }
        public List<string> Opened { get; } = [];
        public Release Release { get; }
        public ReleaseAsset Asset { get; }
        public string ZipPath { get; }
        public UpdateService Service { get; }

        public Rig(string? releaseHash = null, bool nullHash = false, HttpStatusCode assetStatus = HttpStatusCode.OK,
            HttpStatusCode hashStatus = HttpStatusCode.OK, TestFolder? game = null,
            params (string Name, byte[] Bytes)[] extra)
        {
            Game = game ?? TestGame.Game();
            _folders.Add(Game);
            var zips = Track(new TestFolder());
            var work = Track(new TestFolder());
            var entries = new List<(string, byte[])> { ("generalsv.exe", FakeExe.BuildLikeRelease(H, TestGame.NewTime)) };
            entries.AddRange(extra);
            (ZipPath, Asset) = TestGame.Zip(zips, [.. entries]);
            byte[] zipBytes = File.ReadAllBytes(ZipPath);
            var asset = Asset;

            Stub = new StubHandler(request =>
            {
                string url = request.RequestUri!.ToString();
                if (url == asset.DownloadUrl.ToString())
                    return assetStatus == HttpStatusCode.OK
                        ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zipBytes) }
                        : new HttpResponseMessage(assetStatus);
                if (url.EndsWith("/commits/" + Tag))
                    return new HttpResponseMessage(hashStatus) { Content = new StringContent(H) };
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

            var http = new HttpClient(Stub);
            Store = new DownloadStore(Path.Combine(work.Path, "downloads"));
            Recorded = new InstalledFilesStore(Path.Combine(work.Path, "installed.json"));
            Release = new Release(Tag, DateTimeOffset.Parse("2026-12-17T08:59:38-08:00"),
                nullHash ? null : releaseHash ?? H, Asset, null);
            Service = new UpdateService(
                new GitHubClient(http), new Downloader(http, Store), Store,
                new Installer(Path.Combine(work.Path, "temp")), Recorded,
                new Uninstaller(Recorded), new SteamIntegrity(Opened.Add));
        }

        public void PlaceZip()
        {
            string target = Store.ZipPath(Tag, Asset);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(ZipPath, target);
        }

        public byte[] ExeBytes => File.ReadAllBytes(Path.Combine(Game.Path, "generalsv.exe"));

        TestFolder Track(TestFolder f) { _folders.Add(f); return f; }

        public void Dispose() => _folders.ForEach(f => f.Dispose());
    }

    [Fact]
    public async Task Install_verifies_and_deletes_the_zip()
    {
        using var rig = new Rig();
        rig.PlaceZip();

        var outcome = await rig.Service.InstallAsync(rig.Release, G, rig.Game.Path, null);

        Assert.True(outcome.Verified);
        Assert.Equal(H, outcome.Detected.Commit!.Hash);
        Assert.False(rig.Service.HasZip(rig.Release, G));
    }

    [Fact]
    public async Task Install_that_leaves_a_different_build_is_not_verified()
    {
        using var rig = new Rig(releaseHash: new string('d', 40));
        rig.PlaceZip();

        var outcome = await rig.Service.InstallAsync(rig.Release, G, rig.Game.Path, null);

        Assert.False(outcome.Verified);
        Assert.Equal(H, outcome.Detected.Commit!.Hash);
        Assert.True(rig.Service.HasZip(rig.Release, G));
        Assert.Contains("generalsv.exe", rig.Recorded.Get(rig.Game.Path));
    }

    [Fact]
    public async Task A_zip_that_cannot_be_deleted_still_gives_a_verified_install()
    {
        using var rig = new Rig();
        rig.PlaceZip();
        string zip = rig.Store.ZipPath(Tag, rig.Asset);
        File.SetAttributes(zip, FileAttributes.ReadOnly);

        try
        {
            var outcome = await rig.Service.InstallAsync(rig.Release, G, rig.Game.Path, null);

            Assert.True(outcome.Verified);
            Assert.Contains("generalsv.exe", rig.Recorded.Get(rig.Game.Path));
        }
        finally
        {
            File.SetAttributes(zip, FileAttributes.Normal);
        }
    }

    [Fact]
    public async Task Install_fetches_a_missing_hash_first()
    {
        using var rig = new Rig(nullHash: true);
        rig.PlaceZip();

        var outcome = await rig.Service.InstallAsync(rig.Release, G, rig.Game.Path, null);

        Assert.True(outcome.Verified);
        var request = Assert.Single(rig.Stub.Requests);
        Assert.EndsWith("/commits/" + Tag, request.RequestUri!.ToString());
    }

    [Fact]
    public async Task Install_stops_when_the_hash_cannot_be_fetched()
    {
        using var rig = new Rig(nullHash: true, hashStatus: HttpStatusCode.InternalServerError);
        rig.PlaceZip();
        byte[] before = rig.ExeBytes;

        await Assert.ThrowsAsync<GitHubException>(() => rig.Service.InstallAsync(rig.Release, G, rig.Game.Path, null));

        Assert.Equal(before, rig.ExeBytes);
        Assert.True(rig.Service.HasZip(rig.Release, G));
    }

    [Fact]
    public async Task Reinstall_downloads_then_installs_in_one_call()
    {
        using var rig = new Rig();
        var progress = new ListProgress();

        var outcome = await rig.Service.ReinstallAsync(rig.Release, G, rig.Game.Path, progress, CancellationToken.None);

        Assert.True(outcome.Verified);
        var request = Assert.Single(rig.Stub.Requests);
        Assert.Equal(rig.Asset.DownloadUrl, request.RequestUri);
        var phases = progress.Items.Select(p => p.Phase).ToList();
        int firstInstalling = phases.IndexOf(OperationPhase.Installing);
        Assert.True(firstInstalling > 0);
        Assert.Equal(OperationPhase.Downloading, phases[0]);
        Assert.All(phases.Take(firstInstalling), p => Assert.Equal(OperationPhase.Downloading, p));
        Assert.All(phases.Skip(firstInstalling), p => Assert.Equal(OperationPhase.Installing, p));
        Assert.Equal(new OperationProgress(OperationPhase.Installing, 1.0), progress.Items[^1]);
    }

    [Fact]
    public async Task Reinstall_skips_the_download_when_the_zip_is_on_disk()
    {
        using var rig = new Rig();
        rig.PlaceZip();

        var outcome = await rig.Service.ReinstallAsync(rig.Release, G, rig.Game.Path, null, CancellationToken.None);

        Assert.True(outcome.Verified);
        Assert.Empty(rig.Stub.Requests);
    }

    [Fact]
    public async Task Reinstall_installs_nothing_when_the_download_fails()
    {
        using var rig = new Rig(assetStatus: HttpStatusCode.NotFound);
        byte[] before = rig.ExeBytes;

        await Assert.ThrowsAsync<DownloadException>(
            () => rig.Service.ReinstallAsync(rig.Release, G, rig.Game.Path, null, CancellationToken.None));

        Assert.Equal(before, rig.ExeBytes);
    }

    [Fact]
    public async Task No_asset_for_the_game()
    {
        using var rig = new Rig();
        var zeroHour = GameDefinition.ZeroHour;

        Assert.False(rig.Service.HasZip(rig.Release, zeroHour));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => rig.Service.DownloadAsync(rig.Release, zeroHour, null, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => rig.Service.InstallAsync(rig.Release, zeroHour, rig.Game.Path, null));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => rig.Service.ReinstallAsync(rig.Release, zeroHour, rig.Game.Path, null, CancellationToken.None));
        Assert.Empty(rig.Stub.Requests);
    }

    [Fact]
    public async Task Install_records_the_names_it_wrote()
    {
        using var rig = new Rig();
        rig.PlaceZip();

        await rig.Service.InstallAsync(rig.Release, G, rig.Game.Path, null);

        Assert.Contains("generalsv.exe", rig.Recorded.Get(rig.Game.Path));
    }

    [Fact]
    public async Task Uninstall_verifies_then_starts_the_Steam_check()
    {
        using var root = new TestFolder();
        string folder = TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870");
        File.WriteAllBytes(Path.Combine(folder, "INI.big"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(folder, "Generals.exe"), [4, 5, 6]);
        File.WriteAllBytes(Path.Combine(folder, "generalsv.exe"), FakeExe.BuildLikeRelease(H, TestGame.NewTime));
        File.WriteAllBytes(Path.Combine(folder, "generalsv.pdb"), [7]);
        using var rig = new Rig();

        var outcome = await rig.Service.UninstallAsync(G, folder);

        Assert.True(outcome.Verified);
        Assert.Equal(InstallKind.Vanilla, outcome.Detected.Kind);
        Assert.Equal(SteamCheck.Started, outcome.Steam);
        Assert.Equal(["steam://validate/2229870"], rig.Opened);
    }

    [Fact]
    public async Task Uninstall_of_a_non_Steam_folder()
    {
        using var rig = new Rig();

        var outcome = await rig.Service.UninstallAsync(G, rig.Game.Path);

        Assert.True(outcome.Verified);
        Assert.Equal(SteamCheck.NotSteam, outcome.Steam);
        Assert.Empty(rig.Opened);
    }

    [Fact]
    public async Task Uninstall_that_fails_does_not_start_Steam()
    {
        using var root = new TestFolder();
        string folder = TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870");
        File.WriteAllBytes(Path.Combine(folder, "INI.big"), [1, 2, 3]);
        string exe = Path.Combine(folder, "generalsv.exe");
        File.WriteAllBytes(exe, FakeExe.BuildLikeRelease(H, TestGame.NewTime));
        using var rig = new Rig();

        using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await Assert.ThrowsAsync<InstallException>(() => rig.Service.UninstallAsync(G, folder));
        }

        Assert.Empty(rig.Opened);
    }

    [Fact]
    public async Task Install_then_uninstall_returns_the_folder_to_Vanilla()
    {
        using var rig = new Rig(extra: ("futuretool.exe", [9, 9]));
        rig.PlaceZip();

        var installed = await rig.Service.InstallAsync(rig.Release, G, rig.Game.Path, null);
        Assert.True(installed.Verified);
        Assert.True(File.Exists(Path.Combine(rig.Game.Path, "futuretool.exe")));

        var outcome = await rig.Service.UninstallAsync(G, rig.Game.Path);

        Assert.True(outcome.Verified);
        Assert.Equal(InstallKind.Vanilla, outcome.Detected.Kind);
        Assert.False(File.Exists(Path.Combine(rig.Game.Path, "futuretool.exe")));
        Assert.False(File.Exists(Path.Combine(rig.Game.Path, "generalsv.exe")));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(rig.Game.Path, "INI.big")));
        Assert.Equal(new byte[] { 4, 5, 6 }, File.ReadAllBytes(Path.Combine(rig.Game.Path, "Generals.exe")));
    }
}
