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
        Assert.Equal("", UpdateRules.StatusText(vanilla, Freshness.NoReleases));
    }

    [Fact] public void ForGame_drops_releases_without_that_games_zip()
    {
        var onlyGenerals = Rel("weekly-a", NewHash, "2026-12-01T00:00:00Z", generals: true, zh: false);
        var onlyZh = Rel("weekly-b", OldHash, "2026-11-01T00:00:00Z", generals: false, zh: true);
        IReadOnlyList<Release> all = [onlyGenerals, New, onlyZh];
        Assert.Equal(["weekly-a", "weekly-2026-12-18"], UpdateRules.ForGame(all, GameKind.Generals).Select(r => r.Tag));
        Assert.Equal(["weekly-2026-12-18", "weekly-b"], UpdateRules.ForGame(all, GameKind.ZeroHour).Select(r => r.Tag));
    }
}
