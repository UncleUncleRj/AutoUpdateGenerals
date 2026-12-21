using System.Text.Json;

namespace AutoUpdateGenerals.Core;

public sealed class SettingsStore(string filePath)
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public Settings Load()
    {
        try
        {
            if (!File.Exists(filePath)) return new Settings();
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(filePath)) ?? new Settings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new Settings();
        }
    }

    public void Save(Settings settings)
    {
        string? folder = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        File.WriteAllText(filePath, JsonSerializer.Serialize(settings, WriteOptions));
    }
}
