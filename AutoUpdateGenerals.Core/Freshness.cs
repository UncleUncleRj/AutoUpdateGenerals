namespace AutoUpdateGenerals.Core;

public enum Freshness
{
    NoReleases,
    NotDetected,
    UpToDate,
    NewerThanLatest,
    NewerAvailable,
}
