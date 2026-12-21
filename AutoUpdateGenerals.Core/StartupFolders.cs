namespace AutoUpdateGenerals.Core;

public static class StartupFolders
{
    public static string? Resolve(Settings settings, GameDefinition game, Func<GameDefinition, string?> registry)
    {
        string? saved = settings.FolderFor(game.Kind);
        return string.IsNullOrWhiteSpace(saved) ? registry(game) : saved;
    }
}
