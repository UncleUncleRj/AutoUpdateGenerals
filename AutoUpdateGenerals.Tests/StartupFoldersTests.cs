using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class StartupFoldersTests
{
    [Fact]
    public void Resolve_prefers_the_saved_folder()
    {
        var settings = new Settings { GeneralsFolder = @"D:\A" };
        bool called = false;

        string? result = StartupFolders.Resolve(settings, GameDefinition.Generals, _ => { called = true; return @"C:\B"; });

        Assert.Equal(@"D:\A", result);
        Assert.False(called);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Resolve_falls_back_to_the_registry(string? saved)
    {
        var settings = new Settings { ZeroHourFolder = saved };

        string? result = StartupFolders.Resolve(settings, GameDefinition.ZeroHour, _ => @"C:\B");

        Assert.Equal(@"C:\B", result);
    }

    [Fact]
    public void Resolve_returns_null_when_neither_exists()
    {
        Assert.Null(StartupFolders.Resolve(new Settings(), GameDefinition.Generals, _ => null));
    }

    [Fact]
    public void Resolve_keeps_a_saved_folder_that_no_longer_exists()
    {
        var settings = new Settings { GeneralsFolder = @"Q:\gone" };

        Assert.Equal(@"Q:\gone", StartupFolders.Resolve(settings, GameDefinition.Generals, _ => @"C:\B"));
    }

    [Fact]
    public void Registry_lookup_never_throws()
    {
        foreach (var game in new[] { GameDefinition.Generals, GameDefinition.ZeroHour })
        {
            string? found = RegistryLocator.FindInstallFolder(game);
            if (found is not null) Assert.False(found.EndsWith('\\'));
        }
    }
}
