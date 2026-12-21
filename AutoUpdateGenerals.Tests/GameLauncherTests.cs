using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class GameLauncherTests
{
    static readonly GameDefinition G = GameDefinition.Generals;
    static readonly EmbeddedCommit Commit = new(TestGame.OldHash, DateTimeOffset.Parse(TestGame.OldTime));

    [Fact]
    public void Community_build_starts_the_community_exe()
    {
        using var root = new TestFolder();
        string f = root.Path;
        Assert.Equal(new PlayTarget(Path.Combine(f, "generalsv.exe"), f),
            GameLauncher.TargetFor(new(InstallKind.Community, Commit), f, G));
    }

    [Fact]
    public void Unknown_build_starts_the_community_exe()
    {
        using var root = new TestFolder();
        string f = root.Path;
        Assert.Equal(new PlayTarget(Path.Combine(f, "generalsv.exe"), f),
            GameLauncher.TargetFor(new(InstallKind.Unknown), f, G));
    }

    [Fact]
    public void Zero_Hour_uses_its_own_exe()
    {
        using var root = new TestFolder();
        string f = root.Path;
        Assert.Equal(new PlayTarget(Path.Combine(f, "generalszh.exe"), f),
            GameLauncher.TargetFor(new(InstallKind.Community, Commit), f, GameDefinition.ZeroHour));
    }

    [Fact]
    public void Vanilla_Steam_install_starts_through_Steam()
    {
        using var root = new TestFolder();
        string steam = TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870");
        Assert.Equal(new PlayTarget("steam://rungameid/2229870", null),
            GameLauncher.TargetFor(new(InstallKind.Vanilla), steam, G));
    }

    [Fact]
    public void Community_build_in_a_Steam_folder_still_starts_the_exe()
    {
        using var root = new TestFolder();
        string steam = TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870");
        Assert.Equal(new PlayTarget(Path.Combine(steam, "generalsv.exe"), steam),
            GameLauncher.TargetFor(new(InstallKind.Community, Commit), steam, G));
    }

    [Fact]
    public void Vanilla_outside_Steam_starts_the_retail_launcher()
    {
        using var root = new TestFolder();
        string f = root.Path;
        Assert.Equal(new PlayTarget(Path.Combine(f, "Generals.exe"), f),
            GameLauncher.TargetFor(new(InstallKind.Vanilla), f, G));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void No_folder_has_no_target(string? folder)
    {
        Assert.Null(GameLauncher.TargetFor(new(InstallKind.Community, Commit), folder, G));
    }

    [Fact]
    public void Not_detected_has_no_target()
    {
        using var root = new TestFolder();
        Assert.Null(GameLauncher.TargetFor(new(InstallKind.NotDetected), root.Path, G));
    }
}
