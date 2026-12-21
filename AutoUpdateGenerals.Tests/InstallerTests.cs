using AutoUpdateGenerals.Core;
using static AutoUpdateGenerals.Tests.TestGame;

namespace AutoUpdateGenerals.Tests;

public class InstallerTests
{
    private static readonly GameDefinition Generals = GameDefinition.Generals;
    private static readonly byte[] NewExe = FakeExe.Build(NewHash, NewTime);

    private static Task<IReadOnlyList<string>> Install(string zip, ReleaseAsset asset, string folder, ListProgress? progress = null) =>
        new Installer().InstallAsync(zip, asset, folder, Generals, progress);

    [Fact]
    public async Task Copies_every_entry_and_leaves_retail_files_alone()
    {
        using var game = Game();
        using var downloads = new TestFolder();
        byte[] pdb = [7, 7, 7];
        byte[] dll = [8, 8];
        var (zip, asset) = Zip(downloads, ("generalsv.exe", NewExe), ("generalsv.pdb", pdb), ("DebugWindow.dll", dll));
        var progress = new ListProgress();

        var names = await Install(zip, asset, game.Path, progress);

        Assert.Equal(["DebugWindow.dll", "generalsv.exe", "generalsv.pdb"], names.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(NewExe, File.ReadAllBytes(Path.Combine(game.Path, "generalsv.exe")));
        Assert.Equal(pdb, File.ReadAllBytes(Path.Combine(game.Path, "generalsv.pdb")));
        Assert.Equal(dll, File.ReadAllBytes(Path.Combine(game.Path, "DebugWindow.dll")));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(game.Path, "INI.big")));
        Assert.Equal(new byte[] { 4, 5, 6 }, File.ReadAllBytes(Path.Combine(game.Path, "Generals.exe")));
        Assert.Empty(Directory.GetFiles(game.Path, "*.tmp"));
        Assert.Equal(new OperationProgress(OperationPhase.Installing, 1.0), progress.Items[^1]);
        Assert.All(progress.Items, p => Assert.Equal(OperationPhase.Installing, p.Phase));
    }

    [Theory]
    [InlineData("tools/sub/extra.exe", "extra.exe")]
    [InlineData(@"..\..\evil.exe", "evil.exe")]
    [InlineData("../../evil.exe", "evil.exe")]
    public async Task Paths_in_entry_names_are_flattened(string entry, string expected)
    {
        using var root = new TestFolder();
        string gameFolder = Path.Combine(root.Path, "a", "b", "game");
        Directory.CreateDirectory(gameFolder);
        var (zip, asset) = Zip(root, (entry, [9, 9]));

        await Install(zip, asset, gameFolder);

        Assert.True(File.Exists(Path.Combine(gameFolder, expected)));
        Assert.False(File.Exists(Path.Combine(root.Path, "a", "b", expected)));
        Assert.False(File.Exists(Path.Combine(root.Path, "a", expected)));
        Assert.False(File.Exists(Path.Combine(root.Path, expected)));
        Assert.Empty(Directory.GetFiles(Path.Combine(root.Path, "a", "b"), "*", SearchOption.TopDirectoryOnly));
        Assert.Empty(Directory.GetFiles(Path.Combine(root.Path, "a"), "*", SearchOption.TopDirectoryOnly));
    }

    [Theory]
    [InlineData("generals.EXE")]
    [InlineData("Maps.BIG")]
    [InlineData("data/Game.dat")]
    public async Task A_retail_name_in_the_zip_stops_the_install_before_any_write(string entry)
    {
        using var game = Game();
        using var downloads = new TestFolder();
        byte[] oldExe = File.ReadAllBytes(Path.Combine(game.Path, "generalsv.exe"));
        var (zip, asset) = Zip(downloads, ("generalsv.exe", NewExe), (entry, [9]));

        var ex = await Assert.ThrowsAsync<InstallException>(() => Install(zip, asset, game.Path));

        Assert.Contains(Path.GetFileName(entry), ex.Message);
        Assert.Equal(oldExe, File.ReadAllBytes(Path.Combine(game.Path, "generalsv.exe")));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(game.Path, "INI.big")));
        Assert.Equal(new byte[] { 4, 5, 6 }, File.ReadAllBytes(Path.Combine(game.Path, "Generals.exe")));
        Assert.False(File.Exists(Path.Combine(game.Path, "Maps.BIG")));
    }

    [Fact]
    public async Task Running_game_is_reported_and_nothing_changes()
    {
        using var game = Game();
        using var downloads = new TestFolder();
        string exe = Path.Combine(game.Path, "generalsv.exe");
        byte[] oldExe = File.ReadAllBytes(exe);
        var (zip, asset) = Zip(downloads, ("generalsv.exe", NewExe), ("DebugWindow.dll", [1]));

        using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var ex = await Assert.ThrowsAsync<InstallException>(() => Install(zip, asset, game.Path));
            Assert.Equal("Close the game and try again.", ex.Message);
        }

        Assert.False(File.Exists(Path.Combine(game.Path, "DebugWindow.dll")));
        Assert.Equal(oldExe, File.ReadAllBytes(exe));
    }

    [Fact]
    public async Task Read_only_target_is_replaced()
    {
        using var game = Game();
        using var downloads = new TestFolder();
        string exe = Path.Combine(game.Path, "generalsv.exe");
        File.SetAttributes(exe, FileAttributes.ReadOnly);
        var (zip, asset) = Zip(downloads, ("generalsv.exe", NewExe));

        await Install(zip, asset, game.Path);

        Assert.Equal(NewExe, File.ReadAllBytes(exe));
    }

    [Fact]
    public async Task Stale_tmp_from_an_interrupted_install_is_removed()
    {
        using var game = Game();
        using var downloads = new TestFolder();
        game.Write("generalsv.exe.tmp", [1, 1, 1]);
        var (zip, asset) = Zip(downloads, ("generalsv.exe", NewExe));

        await Install(zip, asset, game.Path);

        Assert.False(File.Exists(Path.Combine(game.Path, "generalsv.exe.tmp")));
        Assert.Equal(NewExe, File.ReadAllBytes(Path.Combine(game.Path, "generalsv.exe")));
    }

    [Fact]
    public async Task Unrelated_tmp_files_are_kept()
    {
        using var game = Game();
        using var downloads = new TestFolder();
        game.Write("notes.tmp", [5]);
        var (zip, asset) = Zip(downloads, ("generalsv.exe", NewExe));

        await Install(zip, asset, game.Path);

        Assert.Equal(new byte[] { 5 }, File.ReadAllBytes(Path.Combine(game.Path, "notes.tmp")));
    }

    [Fact]
    public async Task Damaged_zip_is_deleted_and_nothing_is_written()
    {
        using var game = Game();
        using var downloads = new TestFolder();
        string exe = Path.Combine(game.Path, "generalsv.exe");
        byte[] oldExe = File.ReadAllBytes(exe);
        var (zip, good) = Zip(downloads, ("generalsv.exe", NewExe), ("DebugWindow.dll", [1]));
        var bad = good with { Sha256 = new string('0', 64) };

        var ex = await Assert.ThrowsAsync<InstallException>(() => Install(zip, bad, game.Path));

        Assert.Equal("The downloaded file was damaged and has been removed. Download it again.", ex.Message);
        Assert.False(File.Exists(zip));
        Assert.Equal(oldExe, File.ReadAllBytes(exe));
        Assert.False(File.Exists(Path.Combine(game.Path, "DebugWindow.dll")));
    }

    [Fact]
    public async Task Missing_game_folder()
    {
        using var downloads = new TestFolder();
        var (zip, asset) = Zip(downloads, ("generalsv.exe", NewExe));
        string missing = Path.Combine(downloads.Path, "nope");

        var ex = await Assert.ThrowsAsync<InstallException>(() => Install(zip, asset, missing));

        Assert.Equal("The game folder no longer exists.", ex.Message);
    }

    [Fact]
    public async Task Vanilla_folder_gets_the_community_exe()
    {
        using var game = Game();
        using var downloads = new TestFolder();
        File.Delete(Path.Combine(game.Path, "generalsv.exe"));
        var (zip, asset) = Zip(downloads, ("generalsv.exe", NewExe));

        await Install(zip, asset, game.Path);

        Assert.Equal(NewExe, File.ReadAllBytes(Path.Combine(game.Path, "generalsv.exe")));
    }

    [Fact]
    public async Task Directory_entries_are_skipped()
    {
        using var game = Game();
        using var downloads = new TestFolder();
        var (zip, asset) = Zip(downloads, ("sub/", []), ("generalsv.exe", NewExe));

        var names = await Install(zip, asset, game.Path);

        Assert.Equal(["generalsv.exe"], names.ToArray());
        Assert.False(File.Exists(Path.Combine(game.Path, "sub")));
        Assert.False(Directory.Exists(Path.Combine(game.Path, "sub")));
    }
}
