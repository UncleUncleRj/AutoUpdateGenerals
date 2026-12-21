namespace AutoUpdateGenerals.Core;

/// <summary>The files a community build is known to add to a game folder.</summary>
public static class CommunityFiles
{
    private static readonly string[] Both =
        ["DebugWindow.dll", "ParticleEditor.dll", "guiedit.exe", "imagepacker.exe", "mapcachebuilder.exe"];

    private static readonly string[] GeneralsOnly = ["generalsv.exe", "W3DViewV.exe", "WorldBuilderV.exe"];

    private static readonly string[] ZeroHourOnly = ["generalszh.exe", "W3DViewZH.exe", "WorldBuilderZH.exe", "wdump.exe"];

    public static IReadOnlyList<string> KnownFor(GameKind kind)
    {
        var baseNames = kind switch
        {
            GameKind.Generals => GeneralsOnly,
            GameKind.ZeroHour => ZeroHourOnly,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        return [.. baseNames.Concat(Both).SelectMany(n => new[] { n, Path.ChangeExtension(n, ".pdb") })];
    }
}
