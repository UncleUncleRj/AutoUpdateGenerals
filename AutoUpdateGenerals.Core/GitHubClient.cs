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

    private Task<string> GetStringAsync(string path, string accept, CancellationToken ct) =>
        GitHubRequest.GetStringAsync(http, BaseUrl + path, accept, ct);
}
