namespace AutoUpdateGenerals.Core;

public sealed record Release(
    string Tag,
    DateTimeOffset CommitTime,
    string? CommitHash,
    ReleaseAsset? GeneralsAsset,
    ReleaseAsset? ZeroHourAsset)
{
    public ReleaseAsset? AssetFor(GameKind kind) => kind switch
    {
        GameKind.Generals => GeneralsAsset,
        GameKind.ZeroHour => ZeroHourAsset,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
