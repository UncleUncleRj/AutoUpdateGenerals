using System.Globalization;
using System.Net;

namespace AutoUpdateGenerals.Core;

internal static class GitHubRequest
{
    public static async Task<string> GetStringAsync(HttpClient http, string url, string accept, CancellationToken ct) =>
        (await GetStringOrNullOnNotFoundAsync(http, url, accept, notFoundIsNull: false, ct))!;

    /// <summary>Like <see cref="GetStringAsync"/>, but a 404 gives null when <paramref name="notFoundIsNull"/> is set.</summary>
    public static async Task<string?> GetStringOrNullOnNotFoundAsync(
        HttpClient http, string url, string accept, bool notFoundIsNull, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("AutoUpdateGenerals");
        request.Headers.Accept.ParseAdd(accept);

        try
        {
            using var response = await http.SendAsync(request, ct);
            if (notFoundIsNull && response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw ErrorFor(response);
            }

            return await response.Content.ReadAsStringAsync(ct);
        }
        catch (HttpRequestException e)
        {
            throw new GitHubException("Could not reach GitHub.", e);
        }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new GitHubException("Could not reach GitHub.", e);
        }
    }

    private static GitHubException ErrorFor(HttpResponseMessage response)
    {
        var status = response.StatusCode;
        if ((status == HttpStatusCode.Forbidden || (int)status == 429)
            && response.Headers.TryGetValues("x-ratelimit-remaining", out var remaining)
            && remaining.FirstOrDefault()?.Trim() == "0")
        {
            if (response.Headers.TryGetValues("x-ratelimit-reset", out var reset)
                && long.TryParse(reset.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            {
                var time = DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime();
                return new GitHubException($"GitHub rate limit reached. Try again after {time:HH:mm}.");
            }

            return new GitHubException("GitHub rate limit reached. Try again later.");
        }

        return new GitHubException($"GitHub returned an error ({(int)status}).");
    }
}
