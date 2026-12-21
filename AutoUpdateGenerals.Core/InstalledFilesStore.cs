using System.Text.Json;

namespace AutoUpdateGenerals.Core;

/// <summary>Remembers which files each install put in a game folder, as a JSON map from folder to names.</summary>
public sealed class InstalledFilesStore(string filePath)
{
    private readonly object _gate = new();

    /// <summary>Throws on an IO error other than a missing file, so a read failure is never taken for an empty record.</summary>
    public IReadOnlyList<string> Get(string gameFolder)
    {
        lock (_gate)
        {
            return Load().TryGetValue(Key(gameFolder), out var names) ? [.. names] : [];
        }
    }

    public void Add(string gameFolder, IEnumerable<string> names)
    {
        lock (_gate)
        {
            var map = Load();
            string key = Key(gameFolder);
            var merged = new HashSet<string>(map.GetValueOrDefault(key) ?? [], StringComparer.OrdinalIgnoreCase);
            foreach (var name in names) merged.Add(name);
            map[key] = [.. merged];
            Save(map);
        }
    }

    public void Clear(string gameFolder)
    {
        lock (_gate)
        {
            var map = Load();
            if (map.Remove(Key(gameFolder))) Save(map);
        }
    }

    static string Key(string folder) => folder.TrimEnd('\\', '/').ToLowerInvariant();

    Dictionary<string, List<string>> Load()
    {
        try
        {
            var loaded = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(filePath));
            return loaded is null
                ? []
                : new Dictionary<string, List<string>>(
                    loaded.Where(p => p.Value is not null), StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or JsonException or NotSupportedException)
        {
            return [];
        }
    }

    void Save(Dictionary<string, List<string>> map)
    {
        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(filePath, JsonSerializer.Serialize(map));
    }
}
