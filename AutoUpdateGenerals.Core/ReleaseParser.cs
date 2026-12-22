using System.Text.Json;

namespace AutoUpdateGenerals.Core;

public static class ReleaseParser
{
    private const string Unexpected = "GitHub sent an unexpected response.";
    private const string DigestPrefix = "sha256:";

    public static IReadOnlyList<Release> Parse(string releasesJson, string tagsJson)
    {
        try
        {
            using var tagsDoc = JsonDocument.Parse(tagsJson);
            using var releasesDoc = JsonDocument.Parse(releasesJson);

            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var tag in ArrayItems(tagsDoc.RootElement))
            {
                hashes[tag.GetProperty("name").GetString()!] =
                    tag.GetProperty("commit").GetProperty("sha").GetString()!;
            }

            var releases = new List<Release>();
            foreach (var item in ArrayItems(releasesDoc.RootElement))
            {
                if (item.GetProperty("draft").GetBoolean())
                {
                    continue;
                }

                var tag = item.GetProperty("tag_name").GetString()!;
                var created = DateTimeOffset.Parse(
                    item.GetProperty("created_at").GetString()!,
                    System.Globalization.CultureInfo.InvariantCulture);
                var assets = ParseAssets(item.GetProperty("assets"));

                releases.Add(new Release(
                    tag,
                    created,
                    hashes.GetValueOrDefault(tag),
                    FindAsset(assets, GameDefinition.Generals.AssetName(tag)),
                    FindAsset(assets, GameDefinition.ZeroHour.AssetName(tag))));
            }

            return releases.OrderByDescending(r => r.CommitTime).ToList();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException
                                      or FormatException or ArgumentNullException)
        {
            throw new GitHubException(Unexpected, e);
        }
    }

    internal static JsonElement.ArrayEnumerator ArrayItems(JsonElement root) =>
        root.ValueKind == JsonValueKind.Array
            ? root.EnumerateArray()
            : throw new InvalidOperationException("Expected a JSON array.");

    internal static List<ReleaseAsset> ParseAssets(JsonElement assets)
    {
        var list = new List<ReleaseAsset>();
        foreach (var a in ArrayItems(assets))
        {
            var asset = ParseAsset(a);
            if (asset is not null)
            {
                list.Add(asset);
            }
        }

        return list;
    }

    internal static ReleaseAsset? ParseAsset(JsonElement a)
    {
        if (a.GetProperty("digest").ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var digest = a.GetProperty("digest").GetString()!;
        if (!digest.StartsWith(DigestPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        return new ReleaseAsset(
            a.GetProperty("name").GetString()!,
            a.GetProperty("size").GetInt64(),
            digest[DigestPrefix.Length..].ToLowerInvariant(),
            new Uri(a.GetProperty("browser_download_url").GetString()!));
    }

    private static ReleaseAsset? FindAsset(List<ReleaseAsset> assets, string name) =>
        assets.FirstOrDefault(a => a.Name == name);
}
