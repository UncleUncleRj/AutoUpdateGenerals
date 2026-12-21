using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace AutoUpdateGenerals.Core;

public sealed partial class GitHubClient(HttpClient http)
{
    private const string BaseUrl = "https://api.github.com/repos/TheSuperHackers/GeneralsGameCode/";
    private const string Unexpected = "GitHub sent an unexpected response.";

    public async Task<IReadOnlyList<Release>> GetReleasesAsync(CancellationToken ct = default)
    {
        var releases = await GetStringAsync("releases?per_page=100", "application/vnd.github+json", ct);
        var tags = await GetStringAsync("tags?per_page=100", "application/vnd.github+json", ct);
        return ReleaseParser.Parse(releases, tags);
    }

    public async Task<string> GetCommitHashAsync(string tag, CancellationToken ct = default)
    {
        var body = (await GetStringAsync($"commits/{Uri.EscapeDataString(tag)}", "application/vnd.github.sha", ct)).Trim();
        return HashPattern().IsMatch(body) ? body : throw new GitHubException(Unexpected);
    }

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex HashPattern();

    private async Task<string> GetStringAsync(string path, string accept, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + path);
        request.Headers.UserAgent.ParseAdd("AutoUpdateGenerals");
        request.Headers.Accept.ParseAdd(accept);

        try
        {
            using var response = await http.SendAsync(request, ct);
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
