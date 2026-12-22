using System.Text.Json;

namespace AutoUpdateGenerals.Core;

public static class AppReleaseParser
{
    public const string ExeName = "AutoUpdateGenerals.App.exe";
    private const string Unexpected = "GitHub sent an unexpected response.";

    /// <summary>Reads one release. Null when it is not a usable app release.</summary>
    public static AppRelease? Parse(string latestReleaseJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(latestReleaseJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("Expected a JSON object.");
            }

            if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
            {
                return null;
            }

            var tag = root.GetProperty("tag_name").GetString()!;
            if (!AppVersion.TryParseTag(tag, out var version))
            {
                return null;
            }

            var exe = ReleaseParser.ParseAssets(root.GetProperty("assets")).FirstOrDefault(a => a.Name == ExeName);
            return exe is null ? null : new AppRelease(tag, version, exe);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException
                                      or FormatException or ArgumentNullException)
        {
            throw new GitHubException(Unexpected, e);
        }
    }
}
