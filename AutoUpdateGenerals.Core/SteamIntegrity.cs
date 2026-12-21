using System.Text.RegularExpressions;

namespace AutoUpdateGenerals.Core;

/// <summary>Asks Steam to verify a game's files. <paramref name="openAddress"/> opens a steam:// address.</summary>
public sealed partial class SteamIntegrity(Action<string> openAddress)
{
    [GeneratedRegex("^\\s*\"(?<key>[^\"]*)\"\\s+\"(?<value>[^\"]*)\"\\s*$", RegexOptions.Multiline)]
    private static partial Regex KeyValue();

    public static string? FindAppId(string gameFolder)
    {
        try
        {
            var folder = new DirectoryInfo(gameFolder.TrimEnd('\\', '/'));
            var common = folder.Parent;
            var steamapps = common?.Parent;
            if (common is null || steamapps is null) return null;
            if (!common.Name.Equals("common", StringComparison.OrdinalIgnoreCase)) return null;
            if (!steamapps.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase)) return null;

            foreach (var manifest in steamapps.EnumerateFiles("appmanifest_*.acf"))
            {
                string? appId = null, installDir = null;
                foreach (Match m in KeyValue().Matches(File.ReadAllText(manifest.FullName)))
                {
                    string key = m.Groups["key"].Value;
                    if (key.Equals("appid", StringComparison.OrdinalIgnoreCase)) appId ??= m.Groups["value"].Value;
                    else if (key.Equals("installdir", StringComparison.OrdinalIgnoreCase)) installDir ??= m.Groups["value"].Value;
                }

                if (installDir is not null && appId is not null
                    && installDir.Equals(folder.Name, StringComparison.OrdinalIgnoreCase)
                    && appId.Length > 0 && appId.All(char.IsAsciiDigit))
                    return appId;
            }
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public SteamCheck Verify(string gameFolder)
    {
        string? appId = FindAppId(gameFolder);
        if (appId is null) return SteamCheck.NotSteam;
        try
        {
            openAddress("steam://validate/" + appId);
            return SteamCheck.Started;
        }
        catch (Exception)
        {
            return SteamCheck.Failed;
        }
    }
}
