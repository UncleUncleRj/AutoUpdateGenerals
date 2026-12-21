using System.ComponentModel;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class SteamIntegrityTests
{
    [Fact]
    public void Finds_the_app_id()
    {
        using var root = new TestFolder();
        Assert.Equal("2229870", SteamIntegrity.FindAppId(TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870")));
    }

    [Fact]
    public void Picks_the_manifest_whose_installdir_matches()
    {
        using var root = new TestFolder();
        TestGame.SteamLayout(root, "Other Game", "111");
        string folder = TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870");
        TestGame.SteamLayout(root, "Third Game", "333");
        Assert.Equal("2229870", SteamIntegrity.FindAppId(folder));
    }

    [Fact]
    public void Installdir_comparison_ignores_case()
    {
        using var root = new TestFolder();
        string folder = TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870");
        string upper = Path.Combine(Path.GetDirectoryName(folder)!, "COMMAND AND CONQUER GENERALS");
        Assert.Equal("2229870", SteamIntegrity.FindAppId(upper));
    }

    [Fact]
    public void Folder_outside_steamapps_common_has_no_app_id()
    {
        using var root = new TestFolder();
        Assert.Null(SteamIntegrity.FindAppId(root.Path));
    }

    [Fact]
    public void No_matching_manifest_has_no_app_id()
    {
        using var root = new TestFolder();
        TestGame.SteamLayout(root, "Other Game", "111");
        string folder = Path.Combine(root.Path, "steamapps", "common", "Command and Conquer Generals");
        Directory.CreateDirectory(folder);
        Assert.Null(SteamIntegrity.FindAppId(folder));
    }

    [Fact]
    public void Non_numeric_app_id_is_rejected()
    {
        using var root = new TestFolder();
        string folder = TestGame.SteamLayout(root, "Command and Conquer Generals", "12/../x");
        Assert.Null(SteamIntegrity.FindAppId(folder));
    }

    [Fact]
    public void Verify_opens_the_validate_address()
    {
        using var root = new TestFolder();
        string folder = TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870");
        var opened = new List<string>();

        var result = new SteamIntegrity(opened.Add).Verify(folder);

        Assert.Equal(SteamCheck.Started, result);
        Assert.Equal(["steam://validate/2229870"], opened);
    }

    [Fact]
    public void Verify_on_a_non_Steam_folder_opens_nothing()
    {
        using var root = new TestFolder();
        var opened = new List<string>();

        var result = new SteamIntegrity(opened.Add).Verify(root.Path);

        Assert.Equal(SteamCheck.NotSteam, result);
        Assert.Empty(opened);
    }

    [Fact]
    public void Verify_reports_a_launcher_failure()
    {
        using var root = new TestFolder();
        string folder = TestGame.SteamLayout(root, "Command and Conquer Generals", "2229870");

        var result = new SteamIntegrity(_ => throw new Win32Exception("no handler")).Verify(folder);

        Assert.Equal(SteamCheck.Failed, result);
    }
}
