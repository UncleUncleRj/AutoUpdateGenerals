namespace AutoUpdateGenerals.Core;

public sealed record GameDefinition(
    GameKind Kind,
    string DisplayName,
    string CommunityExe,
    string MarkerFile,
    string AssetPrefix,
    string RegistrySubKey)
{
    public static GameDefinition Generals { get; } = new(
        GameKind.Generals, "Generals", "generalsv.exe", "INI.big", "generals",
        @"SOFTWARE\Electronic Arts\EA Games\Generals");

    public static GameDefinition ZeroHour { get; } = new(
        GameKind.ZeroHour, "Zero Hour", "generalszh.exe", "INIZH.big", "generalszh",
        @"SOFTWARE\Electronic Arts\EA Games\Command and Conquer Generals Zero Hour");

    public static GameDefinition For(GameKind kind) => kind switch
    {
        GameKind.Generals => Generals,
        GameKind.ZeroHour => ZeroHour,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public GameDefinition Other => Kind == GameKind.Generals ? ZeroHour : Generals;

    public string AssetName(string tag) => $"{AssetPrefix}-{tag}.zip";
}
