using System.Net;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class AppUpdateClientTests
{
    private const string Exe = "AutoUpdateGenerals.App.exe";

    internal static string ReleaseJson(
        string tag = "v1.1.0", bool prerelease = false, string assetName = Exe, string? digest = "sha256:C44BA3CAEFFCDCCD1B2006F7FF20E795252B1CE")
    {
        string digestJson = digest is null ? "null" : $"\"{digest}\"";
        return $$"""
            {"tag_name":"{{tag}}","draft":false,"prerelease":{{(prerelease ? "true" : "false")}},
             "assets":[{"name":"{{assetName}}","size":65062724,"digest":{{digestJson}},
             "browser_download_url":"https://github.com/UncleUncleRj/AutoUpdateGenerals/releases/download/{{tag}}/{{assetName}}"}]}
            """;
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static AppUpdateClient ClientFor(StubHandler stub) => new(new HttpClient(stub));

    [Fact]
    public async Task Latest_release_with_exe_asset_is_parsed()
    {
        var release = await ClientFor(new StubHandler(_ => Json(ReleaseJson()))).GetLatestAsync();

        Assert.NotNull(release);
        Assert.Equal("v1.1.0", release.Tag);
        Assert.Equal(new Version(1, 1, 0), release.Version);
        Assert.Equal("c44ba3caeffcdccd1b2006f7ff20e795252b1ce", release.Exe.Sha256);
        Assert.Equal(65062724, release.Exe.Size);
        Assert.Equal(new Uri("https://github.com/UncleUncleRj/AutoUpdateGenerals/releases/download/v1.1.0/AutoUpdateGenerals.App.exe"),
                     release.Exe.DownloadUrl);
    }

    [Fact]
    public async Task Request_goes_to_the_app_repository_with_a_generic_user_agent()
    {
        var stub = new StubHandler(_ => Json(ReleaseJson()));
        await ClientFor(stub).GetLatestAsync();

        var request = Assert.Single(stub.Requests);
        Assert.Equal("https://api.github.com/repos/UncleUncleRj/AutoUpdateGenerals/releases/latest", AppUpdateClient.LatestReleaseUrl);
        Assert.Equal(AppUpdateClient.LatestReleaseUrl, request.RequestUri!.ToString());
        Assert.Equal("AutoUpdateGenerals", request.Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData("v1.2", Exe, "sha256:ab", false)]
    [InlineData("nightly", Exe, "sha256:ab", false)]
    [InlineData("v1.2.3-beta", Exe, "sha256:ab", false)]
    [InlineData("v1.2.0", "other.bin", "sha256:ab", false)]
    [InlineData("v1.2.0", Exe, null, false)]
    [InlineData("v1.2.0", "AutoUpdateGenerals.App.zip", "sha256:ab", false)]
    [InlineData("v1.2.0", Exe, "sha256:ab", true)]
    public async Task Unusable_release_gives_null(string tag, string asset, string? digest, bool prerelease)
    {
        var json = ReleaseJson(tag, prerelease, asset, digest);
        Assert.Null(await ClientFor(new StubHandler(_ => Json(json))).GetLatestAsync());
    }

    [Fact]
    public async Task Not_found_gives_null() =>
        Assert.Null(await ClientFor(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound))).GetLatestAsync());

    [Fact]
    public async Task Server_error_throws_GitHubException() =>
        await Assert.ThrowsAsync<GitHubException>(() =>
            ClientFor(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError))).GetLatestAsync());

    [Fact]
    public async Task Malformed_json_throws_GitHubException() =>
        await Assert.ThrowsAsync<GitHubException>(() =>
            ClientFor(new StubHandler(_ => Json("{ nope"))).GetLatestAsync());
}
