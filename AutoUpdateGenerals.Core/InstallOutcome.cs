namespace AutoUpdateGenerals.Core;

/// <summary>The result of an install: what the folder holds now, and whether it is the release asked for.</summary>
public sealed record InstallOutcome(InstalledBuild Detected, bool Verified);
