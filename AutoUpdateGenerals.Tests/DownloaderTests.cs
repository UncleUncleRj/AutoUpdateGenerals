using System.Net;
using System.Security.Cryptography;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class DownloaderTests
{
    private static byte[] RandomBody(int length = 300_000)
    {
        var bytes = new byte[length];
        new Random(42).NextBytes(bytes);
        return bytes;
    }

    private static ReleaseAsset Asset(byte[] bytes) => new(
        "generals-t1.zip", bytes.Length,
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
        new Uri("https://example.test/download/generals-t1.zip"));

    private static StubHandler Serving(byte[] body) => new(_ => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(body),
    });

    private static StubHandler Serving(Func<HttpContent> content) => new(_ => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = content(),
    });

    [Fact]
    public async Task Good_download_lands_at_ZipPath()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody();
        var asset = Asset(body);
        var stub = Serving(body);
        var progress = new ListProgress();

        string path = await new Downloader(new HttpClient(stub), store)
            .DownloadAsync("t1", asset, progress, CancellationToken.None);

        Assert.Equal(store.ZipPath("t1", asset), path);
        Assert.Equal(body, File.ReadAllBytes(path));
        Assert.False(File.Exists(store.PartPath("t1", asset)));
        Assert.Equal(new OperationProgress(OperationPhase.Downloading, 1.0), progress.Items[^1]);
        Assert.All(progress.Items, p => Assert.Equal(OperationPhase.Downloading, p.Phase));
        for (int i = 1; i < progress.Items.Count; i++)
            Assert.True(progress.Items[i].Fraction >= progress.Items[i - 1].Fraction);

        var request = Assert.Single(stub.Requests);
        Assert.Equal(asset.DownloadUrl, request.RequestUri);
        Assert.Equal("AutoUpdateGenerals", request.Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task Existing_zip_is_reused_without_a_request()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody(1000);
        var asset = Asset(body);
        string existing = folder.Write(@"t1\generals-t1.zip", body);
        var stub = Serving(body);

        string path = await new Downloader(new HttpClient(stub), store)
            .DownloadAsync("t1", asset, null, CancellationToken.None);

        Assert.Equal(existing, path);
        Assert.Empty(stub.Requests);
    }

    [Fact]
    public async Task Wrong_size()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody(2000);
        var asset = Asset(body) with { Size = body.Length + 1 };

        var ex = await Assert.ThrowsAsync<DownloadException>(() =>
            new Downloader(new HttpClient(Serving(body)), store)
                .DownloadAsync("t1", asset, null, CancellationToken.None));

        Assert.Equal("Download did not match the size GitHub reported.", ex.Message);
        Assert.False(File.Exists(store.ZipPath("t1", asset)));
        Assert.False(File.Exists(store.PartPath("t1", asset)));
    }

    [Fact]
    public async Task Wrong_checksum()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody(2000);
        var asset = Asset(body) with { Sha256 = new string('0', 64) };

        var ex = await Assert.ThrowsAsync<DownloadException>(() =>
            new Downloader(new HttpClient(Serving(body)), store)
                .DownloadAsync("t1", asset, null, CancellationToken.None));

        Assert.Equal("Download did not match the checksum GitHub reported.", ex.Message);
        Assert.False(File.Exists(store.ZipPath("t1", asset)));
        Assert.False(File.Exists(store.PartPath("t1", asset)));
    }

    [Fact]
    public async Task Not_found()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        var asset = Asset(RandomBody(2000));
        var stub = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var ex = await Assert.ThrowsAsync<DownloadException>(() =>
            new Downloader(new HttpClient(stub), store)
                .DownloadAsync("t1", asset, null, CancellationToken.None));

        Assert.Equal("Download failed (404).", ex.Message);
        Assert.False(File.Exists(store.PartPath("t1", asset)));
        Assert.False(File.Exists(store.ZipPath("t1", asset)));
    }

    [Fact]
    public async Task Connection_drops_mid_stream()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody();
        var asset = Asset(body);
        var stub = Serving(() => new FaultyContent(body, 100_000, () => throw new IOException("connection reset")));

        var ex = await Assert.ThrowsAsync<DownloadException>(() =>
            new Downloader(new HttpClient(stub), store)
                .DownloadAsync("t1", asset, null, CancellationToken.None));

        Assert.Equal("Download was interrupted.", ex.Message);
        Assert.False(File.Exists(store.PartPath("t1", asset)));
        Assert.False(File.Exists(store.ZipPath("t1", asset)));
    }

    [Fact]
    public async Task Retry_after_a_dropped_connection_succeeds()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody();
        var asset = Asset(body);
        var dropping = Serving(() => new FaultyContent(body, 100_000, () => throw new IOException("connection reset")));

        await Assert.ThrowsAsync<DownloadException>(() =>
            new Downloader(new HttpClient(dropping), store)
                .DownloadAsync("t1", asset, null, CancellationToken.None));

        string path = await new Downloader(new HttpClient(Serving(body)), store)
            .DownloadAsync("t1", asset, null, CancellationToken.None);

        Assert.Equal(body, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task Cancellation_removes_the_part_file()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody();
        var asset = Asset(body);
        using var cts = new CancellationTokenSource();
        var stub = Serving(() => new FaultyContent(body, 100_000, cts.Cancel));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new Downloader(new HttpClient(stub), store)
                .DownloadAsync("t1", asset, null, cts.Token));

        Assert.False(File.Exists(store.PartPath("t1", asset)));
        Assert.False(File.Exists(store.ZipPath("t1", asset)));
    }

    [Fact]
    public async Task A_stalled_download_is_interrupted_and_the_part_file_removed()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody();
        var asset = Asset(body);
        var stub = Serving(() => new StalledContent(body, 5_000));
        var downloader = new Downloader(new HttpClient(stub), store, TimeSpan.FromMilliseconds(300));

        var ex = await Assert.ThrowsAsync<DownloadException>(() =>
            downloader.DownloadAsync("t1", asset, null, CancellationToken.None)).WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal("Download was interrupted.", ex.Message);
        Assert.False(File.Exists(store.PartPath("t1", asset)));
        Assert.False(File.Exists(store.ZipPath("t1", asset)));
    }

    [Fact]
    public async Task A_slow_but_steady_download_is_not_interrupted()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody(40_000);
        var asset = Asset(body);
        var stub = Serving(() => new StalledContent(body, body.Length));
        var downloader = new Downloader(new HttpClient(stub), store, TimeSpan.FromMilliseconds(300));

        string path = await downloader.DownloadAsync("t1", asset, null, CancellationToken.None);

        Assert.Equal(body, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task A_stale_part_file_is_overwritten()
    {
        using var folder = new TestFolder();
        var store = new DownloadStore(folder.Path);
        byte[] body = RandomBody(5000);
        var asset = Asset(body);
        folder.Write(@"t1\generals-t1.zip.part", new byte[9999]);

        string path = await new Downloader(new HttpClient(Serving(body)), store)
            .DownloadAsync("t1", asset, null, CancellationToken.None);

        Assert.Equal(body, File.ReadAllBytes(path));
        Assert.False(File.Exists(store.PartPath("t1", asset)));
    }

    /// <summary>Serves <paramref name="body"/>, but runs <paramref name="onReached"/> once
    /// <paramref name="afterBytes"/> bytes have been read (it may throw or cancel).</summary>
    private sealed class FaultyContent(byte[] body, int afterBytes, Action onReached) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(body).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = body.Length;
            return true;
        }

        protected override Task<Stream> CreateContentReadStreamAsync() =>
            Task.FromResult<Stream>(new FaultyStream(body, afterBytes, onReached));
    }

    /// <summary>Serves the first <paramref name="afterBytes"/> bytes, then never returns another byte
    /// until the read is cancelled.</summary>
    private sealed class StalledContent(byte[] body, int afterBytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(body).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = body.Length;
            return true;
        }

        protected override Task<Stream> CreateContentReadStreamAsync() =>
            Task.FromResult<Stream>(new StalledStream(body, afterBytes));
    }

    private sealed class StalledStream(byte[] body, int afterBytes) : Stream
    {
        private int _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => body.Length;
        public override long Position { get => _position; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_position >= body.Length) return 0;
            if (_position >= afterBytes)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            await Task.Delay(20, cancellationToken);
            int n = Math.Min(Math.Min(buffer.Length, 1_000), afterBytes - _position);
            body.AsSpan(_position, n).CopyTo(buffer.Span);
            _position += n;
            return n;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class FaultyStream(byte[] body, int afterBytes, Action onReached) : Stream
    {
        private int _position;
        private bool _fired;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => body.Length;
        public override long Position { get => _position; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) =>
            Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (!_fired && _position >= afterBytes)
            {
                _fired = true;
                onReached();
            }

            int n = Math.Min(buffer.Length, Math.Min(body.Length - _position, _fired ? int.MaxValue : afterBytes - _position));
            body.AsSpan(_position, n).CopyTo(buffer);
            _position += n;
            return n;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Read(buffer.Span));
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
