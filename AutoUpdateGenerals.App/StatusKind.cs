namespace AutoUpdateGenerals.App;

/// <summary>What a row's status dot shows: grey, red, green, amber, blue, amber, red.</summary>
public enum StatusKind
{
    Checking,
    NotDetected,
    UpToDate,
    NewerAvailable,
    Working,
    Ready,
    Error,
}
