namespace AutoUpdateGenerals.Core;

public sealed class Settings
{
    public string? GeneralsFolder { get; set; }
    public string? ZeroHourFolder { get; set; }

    public string? FolderFor(GameKind kind) => kind switch
    {
        GameKind.Generals => GeneralsFolder,
        GameKind.ZeroHour => ZeroHourFolder,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public void SetFolder(GameKind kind, string? folder)
    {
        switch (kind)
        {
            case GameKind.Generals: GeneralsFolder = folder; break;
            case GameKind.ZeroHour: ZeroHourFolder = folder; break;
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }
}
