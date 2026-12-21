namespace AutoUpdateGenerals.Core;

/// <summary>The result of an uninstall. <paramref name="Steam"/> is null unless the folder was verified Vanilla.</summary>
public sealed record UninstallOutcome(InstalledBuild Detected, bool Verified, SteamCheck? Steam);
