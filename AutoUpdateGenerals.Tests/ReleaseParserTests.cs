using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class ReleaseParserTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static IReadOnlyList<Release> ParseFixtures() =>
        ReleaseParser.Parse(Fixture("releases.json"), Fixture("tags.json"));

    private static string Rel(string tag, string created, bool draft = false, string assets = "[]") =>
        $$"""{"tag_name":"{{tag}}","draft":{{(draft ? "true" : "false")}},"created_at":"{{created}}","assets":{{assets}}}""";

    private static string Asset(string name, string? digest) =>
        $$"""{"name":"{{name}}","size":10,"digest":{{(digest is null ? "null" : $"\"{digest}\"")}},"browser_download_url":"https://example.com/{{name}}"}""";

    [Fact]
    public void Parses_the_fixtures()
    {
        var r = ParseFixtures();
        Assert.Equal(["weekly-2026-12-18", "weekly-2026-12-11", "weekly-2026-12-04"], r.Select(x => x.Tag));
        Assert.Equal("487357021b473bf62ee74a0e520563d074d900b4", r[0].CommitHash);
        Assert.Equal(DateTimeOffset.Parse("2026-12-17T16:59:38Z"), r[0].CommitTime);
        var g = r[0].AssetFor(GameKind.Generals)!;
        Assert.Equal(("generals-weekly-2026-12-18.zip", 31525947L, "0256850d4a2b9db7069e5e490d265280122dcf70d7b0757291fc6d17d261e97a"),
                     (g.Name, g.Size, g.Sha256));
        Assert.Equal("https://github.com/TheSuperHackers/GeneralsGameCode/releases/download/weekly-2026-12-18/generals-weekly-2026-12-18.zip",
                     g.DownloadUrl.ToString());
        Assert.Equal(33312759L, r[0].AssetFor(GameKind.ZeroHour)!.Size);
        Assert.Equal("47efd7846565904e6c9ae297ee60327fe2877258", r[1].CommitHash);
    }

    [Fact]
    public void Release_with_no_tag_entry_has_no_hash() => Assert.Null(ParseFixtures()[2].CommitHash);

    [Fact]
    public void Drafts_are_dropped()
    {
        var json = $"[{Rel("a", "2026-01-02T00:00:00Z")},{Rel("b", "2026-01-03T00:00:00Z", draft: true)}]";
        Assert.Equal(["a"], ReleaseParser.Parse(json, "[]").Select(x => x.Tag));
    }

    [Fact]
    public void Unsorted_input_comes_back_newest_first()
    {
        var json = $"[{Rel("old", "2026-01-01T00:00:00Z")},{Rel("new", "2026-03-01T00:00:00Z")},{Rel("mid", "2026-02-01T00:00:00Z")}]";
        Assert.Equal(["new", "mid", "old"], ReleaseParser.Parse(json, "[]").Select(x => x.Tag));
    }

    [Fact]
    public void Release_missing_one_games_zip()
    {
        var json = $"[{Rel("t", "2026-01-01T00:00:00Z", assets: $"[{Asset("generals-t.zip", "sha256:abc")}]")}]";
        var r = ReleaseParser.Parse(json, "[]")[0];
        Assert.NotNull(r.AssetFor(GameKind.Generals));
        Assert.Null(r.AssetFor(GameKind.ZeroHour));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("md5:abc")]
    public void Asset_without_a_sha256_digest_is_absent(string? digest)
    {
        var json = $"[{Rel("t", "2026-01-01T00:00:00Z", assets: $"[{Asset("generals-t.zip", digest)}]")}]";
        Assert.Null(ReleaseParser.Parse(json, "[]")[0].AssetFor(GameKind.Generals));
    }

    [Fact]
    public void Release_with_no_assets_is_kept_with_both_assets_null()
    {
        var r = Assert.Single(ReleaseParser.Parse($"[{Rel("t", "2026-01-01T00:00:00Z")}]", "[]"));
        Assert.Null(r.AssetFor(GameKind.Generals));
        Assert.Null(r.AssetFor(GameKind.ZeroHour));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("[{\"tag_name\":5}]")]
    public void Bad_json_throws(string json) =>
        Assert.Equal("GitHub sent an unexpected response.", Assert.Throws<GitHubException>(() => ReleaseParser.Parse(json, "[]")).Message);
}
