namespace AutoUpdateGenerals.Core;

/// <summary>The single guard that keeps the app from ever writing or deleting a retail game file.</summary>
public static class RetailFiles
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "BINKW32.DLL", "BrowserEngine.dll", "Game.dat", "Generals.dat", "Generals.exe", "langdata.dat",
        "mss32.dll", "P2XDLL.DLL", "patchget.dat", "patchw32.dll", "steam_api.dll", "WorldBuilder.exe",
    };

    public static bool IsRetail(string fileName) =>
        Names.Contains(fileName) || fileName.EndsWith(".big", StringComparison.OrdinalIgnoreCase);
}
