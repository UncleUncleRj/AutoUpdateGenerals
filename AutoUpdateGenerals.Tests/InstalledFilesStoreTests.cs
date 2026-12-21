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

    [Fact]
    public void Adds_from_many_threads_are_all_kept()
    {
        using var temp = new TestFolder();
        var store = new InstalledFilesStore(Path.Combine(temp.Path, "installed.json"));

        Parallel.For(0, 40, new ParallelOptions { MaxDegreeOfParallelism = 8 },
            i => store.Add($@"C:\Games\Folder{i}", [$"file{i}.exe"]));

        for (int i = 0; i < 40; i++)
            Assert.Equal([$"file{i}.exe"], store.Get($@"C:\Games\Folder{i}"));
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_an_error_and_is_not_overwritten()
    {
        using var temp = new TestFolder();
        string file = Path.Combine(temp.Path, "installed.json");
        var store = new InstalledFilesStore(file);
        store.Add(@"C:\Games\One", ["a.exe"]);

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Throws<IOException>(() => store.Get(@"C:\Games\One"));
            Assert.Throws<IOException>(() => store.Add(@"C:\Games\Two", ["b.exe"]));
        }

        Assert.Equal(["a.exe"], store.Get(@"C:\Games\One"));
        Assert.Empty(store.Get(@"C:\Games\Two"));
    }

    [Fact]
    public void A_missing_file_reads_as_empty()
    {
        using var temp = new TestFolder();
        var store = new InstalledFilesStore(Path.Combine(temp.Path, "none", "installed.json"));

        Assert.Empty(store.Get(@"C:\Games\One"));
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
