using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class InstalledFilesStoreTests
{
    [Fact]
    public void Add_unions_and_Get_ignores_case_and_trailing_backslash()
    {
        using var temp = new TestFolder();
        var store = new InstalledFilesStore(Path.Combine(temp.Path, "installed.json"));
        store.Add(@"C:\Games\Gen", ["a.exe"]);
        store.Add(@"c:\games\gen\", ["A.EXE", "b.dll"]);

        var names = store.Get(@"C:\Games\Gen");
        Assert.Equal(2, names.Count);
        Assert.Contains("a.exe", names, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("b.dll", names, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Clear_removes_only_that_folder()
    {
        using var temp = new TestFolder();
        var store = new InstalledFilesStore(Path.Combine(temp.Path, "installed.json"));
        store.Add(@"C:\Games\One", ["a.exe"]);
        store.Add(@"C:\Games\Two", ["b.exe"]);

        store.Clear(@"C:\Games\One");

        Assert.Empty(store.Get(@"C:\Games\One"));
        Assert.Equal(["b.exe"], store.Get(@"C:\Games\Two"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{bad")]
    [InlineData("null")]
    public void Unreadable_file_reads_as_empty_and_can_be_written_again(string content)
    {
        using var temp = new TestFolder();
        string file = Path.Combine(temp.Path, "installed.json");
        File.WriteAllText(file, content);
        var store = new InstalledFilesStore(file);

        Assert.Empty(store.Get(@"C:\Games\Gen"));
        store.Add(@"C:\Games\Gen", ["a.exe"]);
        Assert.Equal(["a.exe"], store.Get(@"C:\Games\Gen"));
    }
}
