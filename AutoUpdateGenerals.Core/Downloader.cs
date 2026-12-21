using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace AutoUpdateGenerals.Core;

public sealed class Downloader(HttpClient http, DownloadStore store)
{
    private const int BufferSize = 81920;

    /// <summary>Downloads <paramref name="asset"/> into the store and returns the zip path.</summary>
    public async Task<string> DownloadAsync(
        string tag, ReleaseAsset asset, IProgress<OperationProgress>? progress, CancellationToken ct)
    {
        string zipPath = store.ZipPath(tag, asset);
        if (store.HasZip(tag, asset))
        {
            return zipPath;
        }

        string partPath = store.PartPath(tag, asset);
        Directory.CreateDirectory(Path.GetDirectoryName(zipPath)!);

        bool finished = false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, asset.DownloadUrl);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("AutoUpdateGenerals", null));

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new DownloadException($"Download failed ({(int)response.StatusCode}).");
            }

            string hash = await WritePartAsync(response, partPath, asset, progress, ct);

            if (new FileInfo(partPath).Length != asset.Size)
            {
                throw new DownloadException("Download did not match the size GitHub reported.");
            }

            if (!string.Equals(hash, asset.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new DownloadException("Download did not match the checksum GitHub reported.");
            }

            File.Move(partPath, zipPath, overwrite: true);
            finished = true;
            return zipPath;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            // A timeout from the HttpClient itself is not the caller cancelling.
            throw new DownloadException("Download was interrupted.", ex);
        }
        finally
        {
            if (!finished)
            {
                TryDelete(partPath);
            }
        }
    }

    private static async Task<string> WritePartAsync(
        HttpResponseMessage response, string partPath, ReleaseAsset asset,
        IProgress<OperationProgress>? progress, CancellationToken ct)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await using var target = new FileStream(
            partPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);

        byte[] buffer = new byte[BufferSize];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
            hasher.AppendData(buffer, 0, read);
            total += read;
            progress?.Report(new OperationProgress(
                OperationPhase.Downloading,
                asset.Size <= 0 ? 1.0 : Math.Min(1.0, (double)total / asset.Size)));
        }

        await target.FlushAsync(ct);
        return Convert.ToHexString(hasher.GetHashAndReset());
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
