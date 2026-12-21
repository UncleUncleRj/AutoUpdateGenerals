using System.IO.Compression;
using System.Security.Cryptography;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public static class TestGame
{
    public const string OldHash = "1f876ba4bf6e582a6d50e37b6ebc715f2a573137";
    public const string OldTime = "2026-11-19 20:55:38 +0100";
    public const string NewHash = "487357021b473bf62ee74a0e520563d074d900b4";
    public const string NewTime = "2026-12-17 08:59:38 -0800";

    /// <summary>Writes a zip with the entry names exactly as given and returns it with a matching asset.</summary>
    public static (string Path, ReleaseAsset Asset) Zip(TestFolder folder, params (string Name, byte[] Bytes)[] entries)
    {
        string path = System.IO.Path.Combine(folder.Path, "release-" + Guid.NewGuid().ToString("N") + ".zip");
        using (var stream = File.Create(path))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var (name, bytes) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var entryStream = entry.Open();
                entryStream.Write(bytes);
            }
        }

        byte[] hash = SHA256.HashData(File.ReadAllBytes(path));
        var asset = new ReleaseAsset(System.IO.Path.GetFileName(path), new FileInfo(path).Length,
            Convert.ToHexString(hash), new Uri("https://example.invalid/" + System.IO.Path.GetFileName(path)));
        return (path, asset);
    }

    public static TestFolder Game()
    {
        var game = new TestFolder();
        game.Write("INI.big", [1, 2, 3]);
        game.Write("Generals.exe", [4, 5, 6]);
        game.Write("generalsv.exe", FakeExe.BuildLikeRelease(OldHash, OldTime));
        return game;
    }

    /// <summary>Builds <c>steamapps\common\installDir</c> plus a matching appmanifest under root; returns the game folder.</summary>
    public static string SteamLayout(TestFolder root, string installDir, string appId)
    {
        string gameFolder = System.IO.Path.Combine(root.Path, "steamapps", "common", installDir);
        Directory.CreateDirectory(gameFolder);
        string manifest = "\"AppState\"\n{\n"
            + $"\t\"appid\"\t\t\"{appId}\"\n"
            + "\t\"Universe\"\t\t\"1\"\n"
            + $"\t\"name\"\t\t\"{installDir}\"\n"
            + "\t\"StateFlags\"\t\t\"4\"\n"
            + $"\t\"installdir\"\t\t\"{installDir}\"\n"
            + "}\n";
        File.WriteAllText(System.IO.Path.Combine(root.Path, "steamapps", $"appmanifest_{appId}.acf"), manifest);
        return gameFolder;
    }
}
