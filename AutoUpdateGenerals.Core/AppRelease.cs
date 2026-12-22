namespace AutoUpdateGenerals.Core;

public sealed record AppRelease(string Tag, Version Version, ReleaseAsset Exe);
