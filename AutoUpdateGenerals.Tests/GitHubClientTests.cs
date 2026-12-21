using System.Net;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class GitHubClientTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static HttpResponseMessage FixtureFor(HttpRequestMessage q) =>
        Json(Fixture(q.RequestUri!.AbsolutePath.EndsWith("/tags") ? "tags.json" : "releases.json"));

    private static GitHubClient ClientFor(StubHandler stub) => new(new HttpClient(stub));

    private static async Task<string> ReleasesError(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        (await Assert.ThrowsAsync<GitHubException>(() => ClientFor(new StubHandler(respond)).GetReleasesAsync())).Message;

    [Fact]
    public async Task GetReleases_makes_exactly_two_calls_with_the_right_headers()
    {
        var stub = new StubHandler(FixtureFor);
        var releases = await ClientFor(stub).GetReleasesAsync();

        Assert.Equal(3, releases.Count);
        Assert.Equal(["https://api.github.com/repos/TheSuperHackers/GeneralsGameCode/releases?per_page=100",
                      "https://api.github.com/repos/TheSuperHackers/GeneralsGameCode/tags?per_page=100"],
                     stub.Requests.Select(q => q.RequestUri!.ToString()).Order());
        Assert.All(stub.Requests, q => Assert.Equal("AutoUpdateGenerals", q.Headers.UserAgent.ToString()));
        Assert.All(stub.Requests, q => Assert.Equal("application/vnd.github+json", q.Headers.Accept.ToString()));
    }

    [Fact]
    public async Task Rate_limit_is_reported_with_its_reset_time()
    {
        var message = await ReleasesError(_ =>
        {
            var r = new HttpResponseMessage(HttpStatusCode.Forbidden);
            r.Headers.TryAddWithoutValidation("x-ratelimit-remaining", "0");
            r.Headers.TryAddWithoutValidation("x-ratelimit-reset", "1797815927");
            return r;
        });
        Assert.Equal($"GitHub rate limit reached. Try again after {DateTimeOffset.FromUnixTimeSeconds(1797815927).ToLocalTime():HH:mm}.", message);
    }

    [Fact]
    public async Task Rate_limit_without_reset_header()
    {
        var message = await ReleasesError(_ =>
        {
            var r = new HttpResponseMessage((HttpStatusCode)429);
            r.Headers.TryAddWithoutValidation("x-ratelimit-remaining", "0");
            return r;
        });
        Assert.Equal("GitHub rate limit reached. Try again later.", message);
    }

    [Fact]
    public async Task Server_error() =>
        Assert.Equal("GitHub returned an error (500).",
            await ReleasesError(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)));

    [Fact]
    public async Task Forbidden_that_is_not_a_rate_limit()
    {
        var message = await ReleasesError(_ =>
        {
            var r = new HttpResponseMessage(HttpStatusCode.Forbidden);
            r.Headers.TryAddWithoutValidation("x-ratelimit-remaining", "12");
            return r;
        });
        Assert.Equal("GitHub returned an error (403).", message);
    }

    [Fact]
    public async Task Network_failure() =>
        Assert.Equal("Could not reach GitHub.", await ReleasesError(_ => throw new HttpRequestException("boom")));

    [Fact]
    public async Task GetCommitHash_requests_the_sha_media_type()
    {
        var stub = new StubHandler(_ => Json("7cd97048734fd6dc4a26e826289fde45339b980f\n"));
        var hash = await ClientFor(stub).GetCommitHashAsync("weekly-2026-12-04");

        Assert.Equal("7cd97048734fd6dc4a26e826289fde45339b980f", hash);
        var request = Assert.Single(stub.Requests);
        Assert.EndsWith("commits/weekly-2026-12-04", request.RequestUri!.ToString());
        Assert.Equal("application/vnd.github.sha", request.Headers.Accept.ToString());
        Assert.Equal("AutoUpdateGenerals", request.Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task GetCommitHash_rejects_a_body_that_is_not_a_hash()
    {
        var client = ClientFor(new StubHandler(_ => Json("<html>")));
        var e = await Assert.ThrowsAsync<GitHubException>(() => client.GetCommitHashAsync("weekly-2026-12-04"));
        Assert.Equal("GitHub sent an unexpected response.", e.Message);
    }
}
