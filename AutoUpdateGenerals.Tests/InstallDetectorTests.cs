using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class InstallDetectorTests
{
    const string Hash = "487357021b473bf62ee74a0e520563d074d900b4";
    const string Time = "2026-12-17 08:59:38 -0800";
    static readonly GameDefinition G = GameDefinition.Generals;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"Q:\no\such\folder")]
    [InlineData(@"C:\bad|path?<>")]
    public void Missing_or_invalid_folder_is_NotDetected(string? folder) =>
        Assert.Equal(new InstalledBuild(InstallKind.NotDetected), InstallDetector.Detect(folder, G));

    [Fact]
    public void Empty_folder_is_NotDetected()
    {
        using var f = new TestFolder();
        Assert.Equal(new InstalledBuild(InstallKind.NotDetected), InstallDetector.Detect(f.Path, G));
    }

    [Fact]
    public void Other_games_folder_is_named()
    {
        using var f = new TestFolder();
        f.Touch("INIZH.big");
        Assert.Equal(new InstalledBuild(InstallKind.NotDetected, null, GameKind.ZeroHour), InstallDetector.Detect(f.Path, G));
    }

    [Fact]
    public void Marker_without_community_exe_is_Vanilla()
    {
        using var f = new TestFolder();
        f.Touch("INI.big");
        f.Touch("Generals.exe");
        Assert.Equal(new InstalledBuild(InstallKind.Vanilla), InstallDetector.Detect(f.Path, G));
    }

    [Fact]
    public void Community_exe_with_hash()
    {
        using var f = new TestFolder();
        f.Touch("INI.big");
        f.Touch("Generals.exe");
        f.Write("generalsv.exe", FakeExe.Build(Hash, Time));
        var b = InstallDetector.Detect(f.Path, G);
        Assert.Equal(InstallKind.Community, b.Kind);
        Assert.Equal(Hash, b.Commit!.Hash);
    }

    [Fact]
    public void Community_exe_without_hash_is_Unknown()
    {
        using var f = new TestFolder();
        f.Touch("INI.big");
        f.Write("generalsv.exe", new byte[1000]);
        Assert.Equal(new InstalledBuild(InstallKind.Unknown), InstallDetector.Detect(f.Path, G));
    }

    [Fact]
    public void Zero_byte_exe_is_Unknown()
    {
        using var f = new TestFolder();
        f.Touch("INI.big");
        f.Write("generalsv.exe", []);
        Assert.Equal(new InstalledBuild(InstallKind.Unknown), InstallDetector.Detect(f.Path, G));
    }

    [Fact]
    public void Both_markers_present_uses_this_games()
    {
        using var f = new TestFolder();
        f.Touch("INI.big");
        f.Touch("INIZH.big");
        var b = InstallDetector.Detect(f.Path, G);
        Assert.Equal(InstallKind.Vanilla, b.Kind);
        Assert.Null(b.OtherGameFound);
    }

    [Fact]
    public void Reads_the_exe_while_it_is_running()
    {
        using var f = new TestFolder();
        f.Touch("INI.big");
        string exePath = f.Write("generalsv.exe", FakeExe.Build(Hash, Time));
        using var held = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.Equal(InstallKind.Community, InstallDetector.Detect(f.Path, G).Kind);
    }

    [Fact]
    public void Exe_that_cannot_be_read_is_Unknown()
    {
        using var f = new TestFolder();
        f.Touch("INI.big");
        string exePath = f.Write("generalsv.exe", FakeExe.Build(Hash, Time));
        using var held = new FileStream(exePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(new InstalledBuild(InstallKind.Unknown), InstallDetector.Detect(f.Path, G));
    }
}
