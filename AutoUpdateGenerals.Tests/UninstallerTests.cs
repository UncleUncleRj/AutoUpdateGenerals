using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class UninstallerTests
{
    static readonly GameDefinition G = GameDefinition.Generals;

    static TestFolder Game()
    {
        var game = TestGame.Game();
        game.Write("generalsv.pdb", [1]);
        game.Write("DebugWindow.dll", [2]);
        game.Write("WorldBuilderV.exe", [3]);
        game.Write("WorldBuilder.exe", [4]);
        game.Write("mss32.dll", [5]);
        game.Write("MyReplay.rep", [6]);
        return game;
    }

    static (InstalledFilesStore Store, TestFolder Temp) NewStore()
    {
        var temp = new TestFolder();
        return (new InstalledFilesStore(Path.Combine(temp.Path, "installed.json")), temp);
    }

    [Fact]
    public void Removes_community_files_and_nothing_else()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;

        var removed = new Uninstaller(store).Uninstall(game.Path, G);

        foreach (var name in new[] { "generalsv.exe", "generalsv.pdb", "DebugWindow.dll", "WorldBuilderV.exe" })
        {
            Assert.Contains(name, removed);
            Assert.False(File.Exists(Path.Combine(game.Path, name)), name);
        }
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(game.Path, "INI.big")));
        Assert.Equal(new byte[] { 4, 5, 6 }, File.ReadAllBytes(Path.Combine(game.Path, "Generals.exe")));
        Assert.Equal(new byte[] { 4 }, File.ReadAllBytes(Path.Combine(game.Path, "WorldBuilder.exe")));
        Assert.Equal(new byte[] { 5 }, File.ReadAllBytes(Path.Combine(game.Path, "mss32.dll")));
        Assert.Equal(new byte[] { 6 }, File.ReadAllBytes(Path.Combine(game.Path, "MyReplay.rep")));
        Assert.Equal(InstallKind.Vanilla, InstallDetector.Detect(game.Path, G).Kind);
    }

    [Fact]
    public void Removes_names_recorded_by_earlier_installs()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;
        store.Add(game.Path, ["futuretool.exe"]);
        game.Touch("futuretool.exe");

        new Uninstaller(store).Uninstall(game.Path, G);

        Assert.False(File.Exists(Path.Combine(game.Path, "futuretool.exe")));
    }

    [Fact]
    public void Recorded_names_are_forgotten_afterwards()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;
        store.Add(game.Path, ["futuretool.exe"]);

        new Uninstaller(store).Uninstall(game.Path, G);

        Assert.Empty(store.Get(game.Path));
    }

    [Theory]
    [InlineData("Generals.exe")]
    [InlineData("INI.big")]
    [InlineData("MSS32.DLL")]
    [InlineData(@"..\outside.txt")]
    [InlineData(@"sub\inner.exe")]
    public void A_recorded_retail_name_or_path_is_never_deleted(string name)
    {
        using var parent = new TestFolder();
        string folder = Path.Combine(parent.Path, "game");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "INI.big"), [1]);
        File.WriteAllBytes(Path.Combine(folder, "Generals.exe"), [2]);
        File.WriteAllBytes(Path.Combine(folder, "mss32.dll"), [3]);
        File.WriteAllBytes(Path.Combine(folder, "generalsv.exe"), FakeExe.Build(TestGame.OldHash, TestGame.OldTime));
        string target = Path.GetFullPath(Path.Combine(folder, name));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllBytes(target, [9]);
        var (store, temp) = NewStore();
        using var _ = temp;
        store.Add(folder, [name]);

        new Uninstaller(store).Uninstall(folder, G);

        Assert.True(File.Exists(target));
    }

    [Theory]
    [InlineData("Generals.exe.")]
    [InlineData("Generals.exe ")]
    [InlineData("Generals.exe:x")]
    [InlineData("INI.big.")]
    [InlineData("C:Generals.exe")]
    [InlineData("GENERA~1.EXE")]
    [InlineData("*.exe")]
    [InlineData("NUL")]
    [InlineData("sub/inner.exe")]
    public void A_recorded_aliasing_name_never_reaches_a_retail_file(string name)
    {
        using var game = new TestFolder();
        game.Write("INI.big", [1]);
        game.Write("Generals.exe", [2]);
        game.Write("generalsv.exe", FakeExe.Build(TestGame.OldHash, TestGame.OldTime));
        var (store, temp) = NewStore();
        using var _ = temp;
        store.Add(game.Path, [name]);

        new Uninstaller(store).Uninstall(game.Path, G);

        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(Path.Combine(game.Path, "INI.big")));
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(game.Path, "Generals.exe")));
    }

    [Fact]
    public void Running_read_only_game_is_reported_and_nothing_is_removed()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;
        store.Add(game.Path, ["futuretool.exe"]);
        string exe = Path.Combine(game.Path, "generalsv.exe");
        File.SetAttributes(exe, FileAttributes.ReadOnly);
        using var held = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read);

        var ex = Assert.Throws<InstallException>(() => new Uninstaller(store).Uninstall(game.Path, G));

        Assert.Equal("Close the game and try again.", ex.Message);
        Assert.True(File.Exists(Path.Combine(game.Path, "generalsv.pdb")));
        Assert.True(File.Exists(Path.Combine(game.Path, "DebugWindow.dll")));
        Assert.Equal(["futuretool.exe"], store.Get(game.Path));
        Assert.True((File.GetAttributes(exe) & FileAttributes.ReadOnly) != 0);
    }

    [Fact]
    public void Running_game_is_reported_and_nothing_is_removed()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;
        store.Add(game.Path, ["futuretool.exe"]);
        using var held = new FileStream(Path.Combine(game.Path, "generalsv.exe"), FileMode.Open, FileAccess.Read, FileShare.Read);

        var ex = Assert.Throws<InstallException>(() => new Uninstaller(store).Uninstall(game.Path, G));

        Assert.Equal("Close the game and try again.", ex.Message);
        Assert.True(File.Exists(Path.Combine(game.Path, "generalsv.pdb")));
        Assert.True(File.Exists(Path.Combine(game.Path, "DebugWindow.dll")));
        Assert.Equal(["futuretool.exe"], store.Get(game.Path));
    }

    [Fact]
    public void Read_only_community_file_is_removed()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;
        File.SetAttributes(Path.Combine(game.Path, "DebugWindow.dll"), FileAttributes.ReadOnly);
        File.SetAttributes(Path.Combine(game.Path, "generalsv.exe"), FileAttributes.ReadOnly);

        new Uninstaller(store).Uninstall(game.Path, G);

        Assert.False(File.Exists(Path.Combine(game.Path, "DebugWindow.dll")));
        Assert.False(File.Exists(Path.Combine(game.Path, "generalsv.exe")));
    }

    [Fact]
    public void Stale_tmp_of_a_community_file_is_removed_and_other_tmp_kept()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;
        game.Touch("generalsv.exe.tmp");
        game.Touch("notes.tmp");

        new Uninstaller(store).Uninstall(game.Path, G);

        Assert.False(File.Exists(Path.Combine(game.Path, "generalsv.exe.tmp")));
        Assert.True(File.Exists(Path.Combine(game.Path, "notes.tmp")));
    }

    [Fact]
    public void Zero_Hour_folder_keeps_Generals_only_names()
    {
        using var game = new TestFolder();
        game.Write("INIZH.big", [1]);
        game.Write("generalsv.exe", [2]);
        game.Write("generalszh.exe", FakeExe.Build(TestGame.OldHash, TestGame.OldTime));
        game.Write("wdump.exe", [3]);
        var (store, temp) = NewStore();
        using var _ = temp;

        new Uninstaller(store).Uninstall(game.Path, GameDefinition.ZeroHour);

        Assert.True(File.Exists(Path.Combine(game.Path, "generalsv.exe")));
        Assert.False(File.Exists(Path.Combine(game.Path, "generalszh.exe")));
        Assert.False(File.Exists(Path.Combine(game.Path, "wdump.exe")));
    }

    [Fact]
    public void Vanilla_folder_is_a_no_op()
    {
        using var game = new TestFolder();
        game.Write("INI.big", [1]);
        game.Write("Generals.exe", [2]);
        var (store, temp) = NewStore();
        using var _ = temp;

        var removed = new Uninstaller(store).Uninstall(game.Path, G);

        Assert.Empty(removed);
        Assert.True(File.Exists(Path.Combine(game.Path, "Generals.exe")));
    }

    [Fact]
    public void Missing_folder()
    {
        var (store, temp) = NewStore();
        using var _ = temp;
        string missing = Path.Combine(temp.Path, "nope");

        var ex = Assert.Throws<InstallException>(() => new Uninstaller(store).Uninstall(missing, G));

        Assert.Equal("The game folder no longer exists.", ex.Message);
    }

    [Fact]
    public void A_record_that_cannot_be_cleared_does_not_fail_the_uninstall()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;
        string recordFile = Path.Combine(temp.Path, "installed.json");
        store.Add(game.Path, ["futuretool.exe"]);
        game.Touch("futuretool.exe");

        IReadOnlyList<string> removed;
        using (new FileStream(recordFile, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            removed = new Uninstaller(store).Uninstall(game.Path, G);
        }

        Assert.Contains("generalsv.exe", removed);
        Assert.Contains("futuretool.exe", removed);
        Assert.False(File.Exists(Path.Combine(game.Path, "generalsv.exe")));
        Assert.False(File.Exists(Path.Combine(game.Path, "futuretool.exe")));
        Assert.Equal(InstallKind.Vanilla, InstallDetector.Detect(game.Path, G).Kind);
    }

    [Fact]
    public void Game_exe_is_deleted_last()
    {
        using var game = Game();
        var (store, temp) = NewStore();
        using var _ = temp;
        using var held = new FileStream(Path.Combine(game.Path, "DebugWindow.dll"), FileMode.Open, FileAccess.Read, FileShare.Read);

        var ex = Assert.Throws<InstallException>(() => new Uninstaller(store).Uninstall(game.Path, G));

        Assert.StartsWith("Uninstall failed:", ex.Message);
        Assert.True(File.Exists(Path.Combine(game.Path, "generalsv.exe")));
        Assert.Equal(InstallKind.Community, InstallDetector.Detect(game.Path, G).Kind);
    }
}
