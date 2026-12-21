using System.Net;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class ReleaseFeedTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static HttpResponseMessage FixtureFor(HttpRequestMessage q) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(Fixture(q.RequestUri!.AbsolutePath.EndsWith("/tags") ? "tags.json" : "releases.json")),
        };

    private static ReleaseFeed FeedFor(StubHandler stub) => new(new GitHubClient(new HttpClient(stub)));

    [Fact]
    public async Task Two_unforced_gets_share_one_fetch()
    {
        var stub = new StubHandler(FixtureFor);
        var feed = FeedFor(stub);
        await feed.GetAsync(false);
        await feed.GetAsync(false);
        Assert.Equal(2, stub.Requests.Count);
    }

    [Fact]
    public async Task Concurrent_unforced_gets_share_one_fetch()
    {
        var stub = new StubHandler(FixtureFor);
        var feed = FeedFor(stub);
        var first = feed.GetAsync(false);
        var second = feed.GetAsync(false);
        await Task.WhenAll(first, second);
        Assert.Equal(2, stub.Requests.Count);
        Assert.Same(await first, await second);
    }

    [Fact]
    public async Task Forced_get_fetches_again()
    {
        var stub = new StubHandler(FixtureFor);
        var feed = FeedFor(stub);
        await feed.GetAsync(false);
        await feed.GetAsync(true);
        Assert.Equal(4, stub.Requests.Count);
    }

    [Fact]
    public async Task A_failed_fetch_is_not_remembered()
    {
        var fail = true;
        var stub = new StubHandler(q => fail ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : FixtureFor(q));
        var feed = FeedFor(stub);

        await Assert.ThrowsAsync<GitHubException>(() => feed.GetAsync(false));
        fail = false;
        var releases = await feed.GetAsync(false);

        Assert.Equal(3, releases.Count);
    }
}
