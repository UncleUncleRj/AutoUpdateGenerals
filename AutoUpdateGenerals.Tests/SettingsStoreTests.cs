using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void Round_trip()
    {
        using var folder = new TestFolder();
        string file = Path.Combine(folder.Path, "new", "sub", "settings.json");
        var store = new SettingsStore(file);

        var settings = new Settings { GeneralsFolder = @"D:\Gen", ZeroHourFolder = @"E:\ZH" };
        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(@"D:\Gen", loaded.GeneralsFolder);
        Assert.Equal(@"E:\ZH", loaded.ZeroHourFolder);
        Assert.Equal(@"D:\Gen", loaded.FolderFor(GameKind.Generals));
        Assert.Equal(@"E:\ZH", loaded.FolderFor(GameKind.ZeroHour));
    }

    [Fact]
    public void Missing_file_gives_empty_settings()
    {
        using var folder = new TestFolder();
        var loaded = new SettingsStore(Path.Combine(folder.Path, "nope.json")).Load();

        Assert.Null(loaded.GeneralsFolder);
        Assert.Null(loaded.ZeroHourFolder);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{not json")]
    [InlineData("[1,2]")]
    public void Unreadable_file_gives_empty_settings(string content)
    {
        using var folder = new TestFolder();
        string file = Path.Combine(folder.Path, "settings.json");
        File.WriteAllText(file, content);
        var store = new SettingsStore(file);

        var loaded = store.Load();

        Assert.Null(loaded.GeneralsFolder);
        Assert.Null(loaded.ZeroHourFolder);

        loaded.SetFolder(GameKind.Generals, @"D:\Gen");
        store.Save(loaded);
        Assert.Equal(@"D:\Gen", store.Load().GeneralsFolder);
    }
}
