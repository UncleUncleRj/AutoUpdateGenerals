using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class UpdateRulesTests
{
    private const string NewHash = "487357021b473bf62ee74a0e520563d074d900b4";
    private const string OldHash = "1f876ba4bf6e582a6d50e37b6ebc715f2a573137";

    private static Release Rel(string tag, string hash, string time, bool generals = true, bool zh = true)
    {
        ReleaseAsset Asset(string prefix) =>
            new($"{prefix}-{tag}.zip", 10, new string('a', 64), new Uri($"https://example.com/{prefix}-{tag}.zip"));
        return new Release(tag, DateTimeOffset.Parse(time), hash,
            generals ? Asset("generals") : null, zh ? Asset("generalszh") : null);
    }

    private static InstalledBuild Community(string hash, DateTimeOffset time) =>
        new(InstallKind.Community, new EmbeddedCommit(hash, time));

    private static readonly Release New = Rel("weekly-2026-12-18", NewHash, "2026-12-17T16:59:38Z");
    private static readonly Release Old = Rel("weekly-2026-11-20", OldHash, "2026-11-19T19:55:38Z");

    [Fact] public void Compare_table()
    {
        Assert.Equal(Freshness.NotDetected,     UpdateRules.Compare(new(InstallKind.NotDetected), New));
        Assert.Equal(Freshness.NotDetected,     UpdateRules.Compare(new(InstallKind.NotDetected), null));
        Assert.Equal(Freshness.NewerAvailable,  UpdateRules.Compare(new(InstallKind.Vanilla), New));
        Assert.Equal(Freshness.NewerAvailable,  UpdateRules.Compare(new(InstallKind.Unknown), New));
        Assert.Equal(Freshness.UpToDate,        UpdateRules.Compare(Community(New.CommitHash!, New.CommitTime), New));
        Assert.Equal(Freshness.NewerAvailable,  UpdateRules.Compare(Community(Old.CommitHash!, Old.CommitTime), New));
        Assert.Equal(Freshness.NewerThanLatest, UpdateRules.Compare(Community(new string('c', 40), New.CommitTime.AddHours(1)), New));
        Assert.Equal(Freshness.NoReleases,      UpdateRules.Compare(new(InstallKind.Vanilla), null));
    }

    [Fact] public void Compare_uses_time_alone_when_the_release_has_no_hash()
    {
        var noHash = New with { CommitHash = null };
        Assert.Equal(Freshness.UpToDate, UpdateRules.Compare(Community(new string('c', 40), New.CommitTime), noHash));
        Assert.Equal(Freshness.NewerAvailable, UpdateRules.Compare(Community(new string('c', 40), New.CommitTime.AddHours(-1)), noHash));
    }

    [Fact] public void Commit_times_in_different_offsets_compare_as_instants()
    {
        var installed = Community(new string('c', 40), DateTimeOffset.Parse("2026-12-17 08:59:38 -08:00"));
        Assert.Equal(Freshness.NewerAvailable, UpdateRules.Compare(installed, New));
    }

    [Fact] public void InstalledLabel_values()
    {
        IReadOnlyList<Release> all = [New, Old];
        Assert.Equal("Not Detected",  UpdateRules.InstalledLabel(new(InstallKind.NotDetected), all));
        Assert.Equal("Vanilla",       UpdateRules.InstalledLabel(new(InstallKind.Vanilla), all));
        Assert.Equal("Unknown build", UpdateRules.InstalledLabel(new(InstallKind.Unknown), all));
        Assert.Equal("weekly-2026-11-20", UpdateRules.InstalledLabel(Community(Old.CommitHash!, Old.CommitTime), all));
        var selfBuilt = new InstalledBuild(InstallKind.Community,
            new("1f876ba4bf6e582a6d50e37b6ebc715f2a573137", new DateTimeOffset(2026, 11, 19, 20, 55, 38, TimeSpan.FromHours(1))));
        Assert.Equal("1f876ba (2026-11-19)", UpdateRules.InstalledLabel(selfBuilt, []));
    }

    [Fact] public void ActionFor_table()
    {
        var onOld = Community(Old.CommitHash!, Old.CommitTime);
        Assert.Equal(ActionKind.None,      UpdateRules.ActionFor(onOld, null, false));
        Assert.Equal(ActionKind.None,      UpdateRules.ActionFor(new(InstallKind.NotDetected), New, true));
        Assert.Equal(ActionKind.Reinstall, UpdateRules.ActionFor(onOld, Old, false));
        Assert.Equal(ActionKind.Reinstall, UpdateRules.ActionFor(onOld, Old, true));
        Assert.Equal(ActionKind.Install,   UpdateRules.ActionFor(onOld, New, true));
        Assert.Equal(ActionKind.Download,  UpdateRules.ActionFor(onOld, New, false));
        Assert.Equal(ActionKind.Download,  UpdateRules.ActionFor(new(InstallKind.Vanilla), New, false));
    }

    [Fact] public void ButtonText_values()
    {
        Assert.Equal("Download",   UpdateRules.ButtonText(ActionKind.None));
        Assert.Equal("Download",   UpdateRules.ButtonText(ActionKind.Download));
        Assert.Equal("Install",    UpdateRules.ButtonText(ActionKind.Install));
        Assert.Equal("Re-install", UpdateRules.ButtonText(ActionKind.Reinstall));
    }

    [Fact] public void UninstallButtonText_values()
    {
        Assert.Equal("Uninstall",     UpdateRules.UninstallButtonText(null));
        Assert.Equal("Confirm? 3...", UpdateRules.UninstallButtonText(3));
        Assert.Equal("Confirm? 2...", UpdateRules.UninstallButtonText(2));
        Assert.Equal("Confirm? 1...", UpdateRules.UninstallButtonText(1));
    }

    [Fact] public void CanUninstall_values()
    {
        Assert.True(UpdateRules.CanUninstall(Community(NewHash, New.CommitTime)));
        Assert.True(UpdateRules.CanUninstall(new(InstallKind.Unknown)));
        Assert.False(UpdateRules.CanUninstall(new(InstallKind.Vanilla)));
        Assert.False(UpdateRules.CanUninstall(new(InstallKind.NotDetected)));
    }

    [Fact] public void StatusText_values()
    {
        var none = new InstalledBuild(InstallKind.NotDetected);
        var vanilla = new InstalledBuild(InstallKind.Vanilla);
        Assert.Equal("No game found", UpdateRules.StatusText(none, Freshness.NotDetected));
        Assert.Equal("This is a Zero Hour folder",
            UpdateRules.StatusText(new(InstallKind.NotDetected, null, GameKind.ZeroHour), Freshness.NotDetected));
        Assert.Equal("This is a Generals folder",
            UpdateRules.StatusText(new(InstallKind.NotDetected, null, GameKind.Generals), Freshness.NotDetected));
        Assert.Equal("Up to date", UpdateRules.StatusText(vanilla, Freshness.UpToDate));
        Assert.Equal("Newer than latest release", UpdateRules.StatusText(vanilla, Freshness.NewerThanLatest));
        Assert.Equal("", UpdateRules.StatusText(vanilla, Freshness.NewerAvailable));
        Assert.Equal("No releases found.", UpdateRules.StatusText(vanilla, Freshness.NoReleases));
    }

    [Fact] public void ForGame_drops_releases_without_that_games_zip()
    {
        var onlyGenerals = Rel("weekly-a", NewHash, "2026-12-01T00:00:00Z", generals: true, zh: false);
        var onlyZh = Rel("weekly-b", OldHash, "2026-11-01T00:00:00Z", generals: false, zh: true);
        IReadOnlyList<Release> all = [onlyGenerals, New, onlyZh];
        Assert.Equal(["weekly-a", "weekly-2026-12-18"], UpdateRules.ForGame(all, GameKind.Generals).Select(r => r.Tag));
        Assert.Equal(["weekly-2026-12-18", "weekly-b"], UpdateRules.ForGame(all, GameKind.ZeroHour).Select(r => r.Tag));
    }

    [Theory]
    [InlineData(OperationPhase.Downloading, 0.0, "Downloading 0%")]
    [InlineData(OperationPhase.Downloading, 0.62, "Downloading 62%")]
    [InlineData(OperationPhase.Downloading, 0.629, "Downloading 62%")]
    [InlineData(OperationPhase.Installing, 0.4, "Installing 40%")]
    [InlineData(OperationPhase.Installing, 1.0, "Installing 100%")]
    [InlineData(OperationPhase.Installing, 1.5, "Installing 100%")]
    [InlineData(OperationPhase.Downloading, -0.2, "Downloading 0%")]
    public void ProgressText_shows_the_whole_percent_of_the_phase(OperationPhase phase, double fraction, string expected) =>
        Assert.Equal(expected, UpdateRules.ProgressText(new OperationProgress(phase, fraction)));

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.629, 62)]
    [InlineData(1.0, 100)]
    [InlineData(7.0, 100)]
    [InlineData(-1.0, 0)]
    public void ProgressPercent_is_whole_and_clamped(double fraction, int expected) =>
        Assert.Equal(expected, UpdateRules.ProgressPercent(fraction));

    [Fact] public void InstallStatus_verified_follows_how_the_build_compares()
    {
        var installed = Community(New.CommitHash!, New.CommitTime);
        Assert.Equal(("Up to date", false), UpdateRules.InstallStatus(new InstallOutcome(installed, true), Freshness.UpToDate));
        Assert.Equal(("", false), UpdateRules.InstallStatus(new InstallOutcome(installed, true), Freshness.NewerAvailable));
        Assert.Equal(("Newer than latest release", false),
            UpdateRules.InstallStatus(new InstallOutcome(installed, true), Freshness.NewerThanLatest));
    }

    [Fact] public void InstallStatus_not_verified_is_an_error()
    {
        var outcome = new InstallOutcome(new InstalledBuild(InstallKind.Unknown), false);
        Assert.Equal(("Install could not be verified", true), UpdateRules.InstallStatus(outcome, Freshness.NewerAvailable));
    }

    [Fact] public void UninstallStatus_texts()
    {
        var vanilla = new InstalledBuild(InstallKind.Vanilla);
        var community = Community(New.CommitHash!, New.CommitTime);
        Assert.Equal(("Uninstall could not be verified", true),
            UpdateRules.UninstallStatus(new UninstallOutcome(community, false, null)));
        Assert.Equal(("Please wait for Steam to finish verifying files", false),
            UpdateRules.UninstallStatus(new UninstallOutcome(vanilla, true, SteamCheck.Started)));
        Assert.Equal(("The mod has been removed, you will need to reinstall Vanilla files manually.", false),
            UpdateRules.UninstallStatus(new UninstallOutcome(vanilla, true, SteamCheck.NotSteam)));
        Assert.Equal(("Removed, but Steam could not be started. Verify the game files in Steam yourself.", true),
            UpdateRules.UninstallStatus(new UninstallOutcome(vanilla, true, SteamCheck.Failed)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(150, false)]
    [InlineData(399, false)]
    [InlineData(400, true)]
    [InlineData(2500, true)]
    public void A_second_click_confirms_only_after_the_delay(int milliseconds, bool confirms)
    {
        Assert.Equal(confirms, UpdateRules.IsConfirmingClick(TimeSpan.FromMilliseconds(milliseconds)));
    }

    [Theory]
    [InlineData("a,b,c", "", null, "a")]              // first load: the newest
    [InlineData("a,b,c", "", "b", "a")]               // first load ignores a stale selection
    [InlineData("a,b,c", "a,b,c", "b", "b")]          // same newest: the selection stays
    [InlineData("a,b,c", "a,b,c", null, "a")]         // same newest, nothing selected: the newest
    [InlineData("a,b,c", "a,b,c", "z", "a")]          // selected tag no longer listed: the newest
    [InlineData("n,a,b", "a,b", "b", "n")]            // a new newest tag: the newest
    [InlineData("a,b", "n,a,b", "b", "a")]            // the newest tag changed (withdrawn): the newest
    [InlineData("", "a,b", "a", null)]                // no releases: nothing
    [InlineData("", "", null, null)]
    public void ChooseTag_follows_the_selection_rule(string tags, string previous, string? selected, string? expected)
    {
        static string[] Split(string s) => s.Length == 0 ? [] : s.Split(',');

        Assert.Equal(expected, UpdateRules.ChooseTag(Split(tags), Split(previous), selected));
    }

    [Theory]
    [InlineData("a", "a", ActionKind.Install, true)]
    [InlineData("a", "b", ActionKind.Install, false)]
    [InlineData(null, "a", ActionKind.Install, false)]
    [InlineData("a", null, ActionKind.Install, false)]
    [InlineData("a", "a", ActionKind.Download, false)]
    [InlineData("a", "a", ActionKind.Reinstall, false)]
    public void Ready_to_install_shows_only_for_the_release_whose_zip_is_ready(
        string? readyTag, string? selectedTag, ActionKind action, bool expected)
    {
        Assert.Equal(expected, UpdateRules.ShowsReadyToInstall(readyTag, selectedTag, action));
        Assert.Equal("Ready to install", UpdateRules.ReadyToInstallText);
    }
}
