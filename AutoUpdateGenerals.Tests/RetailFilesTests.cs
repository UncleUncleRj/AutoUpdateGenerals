using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class RetailFilesTests
{
    [Theory]
    [InlineData("BINKW32.DLL")] [InlineData("BrowserEngine.dll")] [InlineData("Game.dat")] [InlineData("Generals.dat")]
    [InlineData("Generals.exe")] [InlineData("langdata.dat")] [InlineData("mss32.dll")] [InlineData("P2XDLL.DLL")]
    [InlineData("patchget.dat")] [InlineData("patchw32.dll")] [InlineData("steam_api.dll")] [InlineData("WorldBuilder.exe")]
    [InlineData("INI.big")] [InlineData("x.big")]
    public void Retail_names_are_retail_in_any_case(string name)
    {
        Assert.True(RetailFiles.IsRetail(name));
        Assert.True(RetailFiles.IsRetail(name.ToUpperInvariant()));
        Assert.True(RetailFiles.IsRetail(name.ToLowerInvariant()));
    }

    [Theory]
    [InlineData("generalsv.exe")] [InlineData("DebugWindow.dll")] [InlineData("guiedit.exe")]
    [InlineData("big")] [InlineData("INI.big.txt")]
    public void Other_names_are_not_retail(string name) => Assert.False(RetailFiles.IsRetail(name));
}
