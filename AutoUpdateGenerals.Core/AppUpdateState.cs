namespace AutoUpdateGenerals.Core;

public enum AppUpdateState
{
    Hidden,
    Downloading,
    WaitingToApply,
    Ready,
    Applying,
    DownloadFailed,
    ApplyFailed,
}
