using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class AppUpdateRulesTests
{
    private static readonly Version V = new(1, 1, 0);

    private static AppRelease Release(Version v) => new(
        "v" + AppVersion.Display(v), v, new ReleaseAsset("AutoUpdateGenerals.App.exe", 1, "ab", new Uri("https://example.test/x")));

    [Fact]
    public void Offer_gives_a_newer_release_to_a_published_exe()
    {
        var latest = Release(V);
        Assert.Same(latest, AppUpdateRules.Offer(latest, new Version(1, 0, 0), true));
    }

    [Fact]
    public void Offer_gives_nothing_otherwise()
    {
        Assert.Null(AppUpdateRules.Offer(Release(V), V, true));
        Assert.Null(AppUpdateRules.Offer(Release(V), new Version(2, 0, 0), true));
        Assert.Null(AppUpdateRules.Offer(null, new Version(1, 0, 0), true));
        Assert.Null(AppUpdateRules.Offer(Release(V), new Version(1, 0, 0), false));
    }

    [Fact]
    public void Published_exe_has_no_app_dll_beside_it()
    {
        using var folder = new TestFolder();
        string exe = folder.Touch(@"pub\AutoUpdateGenerals.App.exe");
        Assert.True(AppUpdateRules.IsPublishedExe(exe));

        folder.Touch(@"pub\AutoUpdateGenerals.App.dll");
        Assert.False(AppUpdateRules.IsPublishedExe(exe));
    }

    [Fact]
    public void Dotnet_host_and_null_are_not_published()
    {
        using var folder = new TestFolder();
        Assert.False(AppUpdateRules.IsPublishedExe(Path.Combine(folder.Path, "DOTNET.EXE")));
        Assert.False(AppUpdateRules.IsPublishedExe(null));
    }

    [Theory]
    [InlineData(AppUpdateState.Hidden, "")]
    [InlineData(AppUpdateState.Downloading, "Downloading Auto Updater version 1.1.0")]
    [InlineData(AppUpdateState.WaitingToApply, "Downloading Auto Updater version 1.1.0")]
    [InlineData(AppUpdateState.Ready, "Auto Updater version 1.1.0 is ready")]
    [InlineData(AppUpdateState.Applying, "Restarting Auto Updater…")]
    [InlineData(AppUpdateState.DownloadFailed, "Auto Updater version 1.1.0 could not be downloaded. Restart the app to try again.")]
    [InlineData(AppUpdateState.ApplyFailed, "the error")]
    public void StatusText_is_exact(AppUpdateState state, string expected) =>
        Assert.Equal(expected, AppUpdateRules.StatusText(state, V, "the error"));

    [Theory]
    [InlineData(AppUpdateState.Hidden, false, false, false, false)]
    [InlineData(AppUpdateState.Downloading, false, true, false, true)]
    [InlineData(AppUpdateState.WaitingToApply, false, true, true, false)]
    [InlineData(AppUpdateState.Ready, false, true, false, true)]
    [InlineData(AppUpdateState.Applying, false, true, true, false)]
    [InlineData(AppUpdateState.DownloadFailed, true, false, false, false)]
    [InlineData(AppUpdateState.ApplyFailed, true, true, false, true)]
    public void Flags_per_state(AppUpdateState s, bool alarm, bool gauge, bool spinner, bool canApply)
    {
        Assert.Equal(alarm, AppUpdateRules.IsAlarm(s));
        Assert.Equal(gauge, AppUpdateRules.ShowsGauge(s));
        Assert.Equal(spinner, AppUpdateRules.ShowsSpinner(s));
        Assert.Equal(canApply, AppUpdateRules.CanPressApply(s));
    }
}
