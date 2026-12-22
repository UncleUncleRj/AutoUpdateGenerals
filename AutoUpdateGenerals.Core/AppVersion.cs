using System.Globalization;

namespace AutoUpdateGenerals.Core;

/// <summary>The app's own version: three numbers, written in a release tag as <c>v1.2.3</c>.</summary>
public static class AppVersion
{
    public static bool TryParseTag(string tag, out Version version)
    {
        version = new Version(0, 0, 0);
        var text = tag.StartsWith('v') ? tag[1..] : tag;
        var parts = text.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        var numbers = new int[3];
        for (int i = 0; i < 3; i++)
        {
            if (parts[i].Length == 0
                || !parts[i].All(char.IsAsciiDigit)
                || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }
        }

        version = new Version(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    public static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    public static bool IsNewer(Version candidate, Version running) =>
        Normalize(candidate).CompareTo(Normalize(running)) > 0;

    public static string Display(Version v)
    {
        var n = Normalize(v);
        return $"{n.Major}.{n.Minor}.{n.Build}";
    }
}
