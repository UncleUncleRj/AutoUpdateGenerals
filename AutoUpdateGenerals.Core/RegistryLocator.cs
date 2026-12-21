using Microsoft.Win32;

namespace AutoUpdateGenerals.Core;

public static class RegistryLocator
{
    public static string? FindInstallFolder(GameDefinition game)
    {
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var key = hklm.OpenSubKey(game.RegistrySubKey);
            if (key?.GetValue("InstallPath") is not string path) return null;
            path = path.TrimEnd('\\');
            return path.Length == 0 ? null : path;
        }
        catch
        {
            return null;
        }
    }
}
