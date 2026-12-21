namespace AutoUpdateGenerals.Core;

public sealed record InstalledBuild(InstallKind Kind, EmbeddedCommit? Commit = null, GameKind? OtherGameFound = null);
