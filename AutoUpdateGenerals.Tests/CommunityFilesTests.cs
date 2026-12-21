using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class CommunityFilesTests
{
    [Fact]
    public void Generals_list()
    {
        var names = CommunityFiles.KnownFor(GameKind.Generals);
        Assert.Equal(16, names.Count);
        Assert.Contains("generalsv.exe", names);
        Assert.Contains("generalsv.pdb", names);
        Assert.Contains("W3DViewV.pdb", names);
        Assert.DoesNotContain("wdump.exe", names);
        Assert.DoesNotContain("generalszh.exe", names);
    }

    [Fact]
    public void ZeroHour_list()
    {
        var names = CommunityFiles.KnownFor(GameKind.ZeroHour);
        Assert.Equal(18, names.Count);
        Assert.Contains("wdump.pdb", names);
        Assert.Contains("WorldBuilderZH.exe", names);
        Assert.DoesNotContain("generalsv.exe", names);
    }

    [Fact]
    public void No_known_name_is_retail()
    {
        foreach (var kind in new[] { GameKind.Generals, GameKind.ZeroHour })
            foreach (var name in CommunityFiles.KnownFor(kind))
                Assert.False(RetailFiles.IsRetail(name), name);
    }
}
