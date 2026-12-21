namespace AutoUpdateGenerals.Core;

public sealed record ReleaseAsset(string Name, long Size, string Sha256, Uri DownloadUrl);
