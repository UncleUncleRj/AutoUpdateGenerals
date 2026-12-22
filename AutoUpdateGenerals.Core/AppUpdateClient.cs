namespace AutoUpdateGenerals.Core;

public sealed class AppUpdateClient(HttpClient http)
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/UncleUncleRj/AutoUpdateGenerals/releases/latest";

    /// <summary>The latest usable release of this app, or null when there is none.</summary>
    public async Task<AppRelease?> GetLatestAsync(CancellationToken ct = default)
    {
        var json = await GitHubRequest.GetStringOrNullOnNotFoundAsync(
            http, LatestReleaseUrl, "application/vnd.github+json", notFoundIsNull: true, ct);
        return json is null ? null : AppReleaseParser.Parse(json);
    }
}
