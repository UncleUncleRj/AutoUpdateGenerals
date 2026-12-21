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

    // Holds every response until released, so a fetch stays genuinely in flight.
    private sealed class GatedHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _count;

        public int RequestCount => Volatile.Read(ref _count);

        public void Release() => _gate.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            await _gate.Task;
            return respond(request);
        }
    }

    [Fact]
    public async Task Concurrent_unforced_gets_share_one_fetch()
    {
        var handler = new GatedHandler(FixtureFor);
        var feed = new ReleaseFeed(new GitHubClient(new HttpClient(handler)));

        var first = feed.GetAsync(false);
        var second = feed.GetAsync(false);

        Assert.False(first.IsCompleted);
        Assert.Equal(1, handler.RequestCount); // one fetch, blocked on its first request
        handler.Release();
        var results = await Task.WhenAll(first, second);

        Assert.Equal(2, handler.RequestCount); // releases + tags, once
        Assert.Same(results[0], results[1]);
    }

    [Fact]
    public async Task A_failed_in_flight_fetch_fails_both_callers_and_a_later_get_retries()
    {
        var fail = true;
        var handler = new GatedHandler(q => fail ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : FixtureFor(q));
        var feed = new ReleaseFeed(new GitHubClient(new HttpClient(handler)));

        var first = feed.GetAsync(false);
        var second = feed.GetAsync(false);
        handler.Release();

        await Assert.ThrowsAsync<GitHubException>(() => first);
        await Assert.ThrowsAsync<GitHubException>(() => second);
        Assert.Equal(1, handler.RequestCount);

        fail = false;
        var releases = await feed.GetAsync(false);

        Assert.Equal(3, releases.Count);
        Assert.Equal(3, handler.RequestCount); // the retry made its own two requests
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
