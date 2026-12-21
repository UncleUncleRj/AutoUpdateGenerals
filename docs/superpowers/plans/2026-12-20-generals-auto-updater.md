# Generals Auto-Updater Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A WPF app with one row each for Generals and Zero Hour that shows the installed community build, lists the GitHub releases, downloads and installs the selected one in the background, and can uninstall it and start Steam's integrity check.

**Architecture:** Everything that can be decided or done without a window lives in `AutoUpdateGenerals.Core` and is unit-tested: reading the build from the exe, parsing releases, the freshness and button rules, download, install. `AutoUpdateGenerals.App` is a thin WPF shell: one view model per row that calls Core and exposes text, flags and a 0-to-1 progress number.

**Tech Stack:** C#, .NET 10 (`net10.0-windows`), WPF, `System.Text.Json`, `System.IO.Compression`, xUnit.

**Spec:** [docs/superpowers/specs/2026-12-20-generals-auto-updater-design.md](../specs/2026-12-20-generals-auto-updater-design.md). Read it first. Where this plan and the spec disagree, the spec wins; say so in your report.

## Global Constraints

- All three projects target `net10.0-windows`. The machine has the .NET 11 SDK and no .NET 10 SDK; the templates emit `net11.0`, so edit each `.csproj` after `dotnet new`. Verified: this builds and tests cleanly here.
- No third-party packages in Core or App. Tests use only what `dotnet new xunit` adds.
- Namespaces: `AutoUpdateGenerals.Core`, `AutoUpdateGenerals.App`, `AutoUpdateGenerals.Tests`. One public type per file, file named after the type.
- `Directory.Build.props` at the repo root sets `Nullable` enable, `ImplicitUsings` enable, `TreatWarningsAsErrors` true.
- Tests never touch the real game folders and never use the network. Use `TestFolder`, byte arrays and `StubHandler` (Task 1 and Task 3). The only exceptions are the opt-in `LiveFact` test (Task 8) and `tools/ui-check.ps1` (Tasks 10 and 11).
- Tasks 1 to 11 never run the app or a script against the real game folders in a way that writes to them. Reading them at startup is allowed. Task 12 is the one real run; the owner allowed it on 2026-12-20, and only the controlling session carries it out.
- Every request to GitHub sets `User-Agent: AutoUpdateGenerals` and nothing that identifies the user.
- GitHub API budget: one release fetch is exactly two calls. No per-row or per-release calls except `commits/<tag>` for a release whose hash is missing, at install time.
- Never write or delete a retail file. `RetailFiles.IsRetail` (Task 6) is the single guard.
- Tasks 1 to 11 never open a `steam://` address. Tests pass a fake launcher; the sandbox folders are not Steam installs. Task 12 starts the real Steam check.
- No task starts the game. Nothing clicks a Play button; `tools/ui-check.ps1` refuses `-Click` on a `*.Play` id. The owner tries Play themselves.
- UI copy is exact, including case and punctuation: `Not Detected`, `Vanilla`, `Unknown build`, `New Version Available!`, `Download`, `Install`, `Re-install`, `Browse…`, `Re-check`, `Checking…`, `Up to date`, `Newer than latest release`, `No game found`, `Ready to install`, `Install could not be verified`, `Close the game and try again.`, `No folder selected`, `(installed)`, `Uninstall`, `Uninstalling…`, `Uninstall could not be verified`, `Please wait for Steam to finish verifying files`, `The mod has been removed, you will need to reinstall Vanilla files manually.`, `Confirm? 3...` (then `2`, `1`; three ASCII full stops), `Play Generals`, `Play Zero Hour`, `Could not start the game.`, `Removed, but Steam could not be started. Verify the game files in Steam yourself.` Window title: `Generals Auto-Updater`.
- Commit locally at the end of each task. Never push. End every commit message with the line `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.
- Already in the repo: `CLAUDE.md`, `.gitignore`, the spec, this plan, and `AutoUpdateGenerals.Tests/Fixtures/releases.json` and `tags.json` (trimmed copies of the real API responses).

## Review Focus

Conditions the spec does not test but a person will hit. Each has a test in the task named.

1. **Saved folder no longer exists** (drive unplugged, game moved): the row shows `Not Detected`, no crash. Task 2.
2. **`settings.json` is empty or corrupt:** the app starts with registry defaults. Task 9.
3. **Download drops mid-stream or the asset returns 404:** an error is shown, no `.part` file is left, and a retry starts clean. Task 5.
4. **GitHub rate limit reached (60 an hour):** the status says so and when it resets; local detection still shows. Task 3.
5. **The game is running, or a target file is read-only:** detection still reads the exe while it is locked; install refuses cleanly when the exe is locked and succeeds over a read-only file. Tasks 2 and 6.

## File Structure

```
Directory.Build.props
AutoUpdateGenerals.slnx                      (or .sln, whichever `dotnet new sln` emits)
AutoUpdateGenerals.Core/
  GameKind.cs  GameDefinition.cs             the two games and their file names
  EmbeddedCommit.cs  CommitScanner.cs        hash + time from exe bytes
  InstallKind.cs  InstalledBuild.cs  InstallDetector.cs
  ReleaseAsset.cs  Release.cs  ReleaseParser.cs  GitHubClient.cs  GitHubException.cs  ReleaseFeed.cs
  Freshness.cs  ActionKind.cs  UpdateRules.cs    every decision and every status/button text
  OperationPhase.cs  OperationProgress.cs
  DownloadStore.cs  Downloader.cs  DownloadException.cs
  RetailFiles.cs  Installer.cs  InstallException.cs
  CommunityFiles.cs  InstalledFilesStore.cs  Uninstaller.cs
  SteamCheck.cs  SteamIntegrity.cs           app id from the steamapps folder; starts steam://validate
  PlayTarget.cs  GameLauncher.cs             what a Play button starts
  InstallOutcome.cs  UninstallOutcome.cs  UpdateService.cs   download / install+verify / re-install / uninstall
  Settings.cs  SettingsStore.cs  AppPaths.cs  RegistryLocator.cs  StartupFolders.cs
AutoUpdateGenerals.App/
  App.xaml(.cs)  MainWindow.xaml(.cs)  MainViewModel.cs
  GameRowView.xaml(.cs)  GameRowViewModel.cs  ReleaseItem.cs  StatusKind.cs  AsyncCommand.cs
AutoUpdateGenerals.Tests/
  TestFolder.cs  StubHandler.cs  ListProgress.cs  FakeExe.cs  LiveFactAttribute.cs
  Fixtures/releases.json  Fixtures/tags.json
  one <Type>Tests.cs per Core type under test
tools/ui-check.ps1
```

---

### Task 1: Solution, game definitions, commit scanner

**Files:**
- Create: `Directory.Build.props`, the solution file, the three projects, `AutoUpdateGenerals.Core/{GameKind,GameDefinition,EmbeddedCommit,CommitScanner}.cs`
- Test: `AutoUpdateGenerals.Tests/{FakeExe.cs,CommitScannerTests.cs,GameDefinitionTests.cs}`

**Interfaces:**
- Produces:
  - `enum GameKind { Generals, ZeroHour }`
  - `sealed record GameDefinition(GameKind Kind, string DisplayName, string CommunityExe, string MarkerFile, string AssetPrefix, string RegistrySubKey)` with `static GameDefinition Generals`, `static GameDefinition ZeroHour`, `static GameDefinition For(GameKind kind)`, `GameDefinition Other { get; }`, `string AssetName(string tag)`
  - `sealed record EmbeddedCommit(string Hash, DateTimeOffset CommitTime)`
  - `static class CommitScanner { static EmbeddedCommit? Find(ReadOnlySpan<byte> exeBytes); }`
  - Test helper `static class FakeExe { static byte[] Build(string? hash, string? time, int nulls = 12, int prefix = 100, int suffix = 50); }`: `prefix` bytes of `0x90`, the hash as ASCII, `nulls` zero bytes, the time as ASCII, `suffix` bytes of `0x90`. A null `hash` or `time` omits that part.

- [ ] **Step 1: Scaffold.** `dotnet new sln -n AutoUpdateGenerals`; `dotnet new classlib -o AutoUpdateGenerals.Core`; `dotnet new wpf -o AutoUpdateGenerals.App`; `dotnet new xunit -o AutoUpdateGenerals.Tests` (the folder already holds `Fixtures/`). Set `<TargetFramework>net10.0-windows</TargetFramework>` in all three. Add all three to the solution; App and Tests reference Core. Delete the template's `Class1.cs` and `UnitTest1.cs`. Write `Directory.Build.props` per Global Constraints and remove the duplicated properties from the project files. In the Tests project, copy `Fixtures\**` to the output directory.

- [ ] **Step 2: Verify the scaffold.** Run: `dotnet build`. Expected: `0 Warning(s)`, `0 Error(s)`.

- [ ] **Step 3: Write the failing tests.**

```csharp
public class GameDefinitionTests
{
    [Fact] public void Generals_values() => Assert.Equal(
        new GameDefinition(GameKind.Generals, "Generals", "generalsv.exe", "INI.big", "generals",
            @"SOFTWARE\Electronic Arts\EA Games\Generals"), GameDefinition.Generals);
    [Fact] public void ZeroHour_values() => Assert.Equal(
        new GameDefinition(GameKind.ZeroHour, "Zero Hour", "generalszh.exe", "INIZH.big", "generalszh",
            @"SOFTWARE\Electronic Arts\EA Games\Command and Conquer Generals Zero Hour"), GameDefinition.ZeroHour);
    [Fact] public void AssetName_and_Other()
    {
        Assert.Equal("generalszh-weekly-2026-12-18.zip", GameDefinition.ZeroHour.AssetName("weekly-2026-12-18"));
        Assert.Same(GameDefinition.ZeroHour, GameDefinition.Generals.Other);
        Assert.Same(GameDefinition.Generals, GameDefinition.For(GameKind.Generals));
    }
}

public class CommitScannerTests
{
    const string Hash = "487357021b473bf62ee74a0e520563d074d900b4";
    const string Time = "2026-12-17 08:59:38 -0800";

    [Fact] public void Finds_hash_and_time()
    {
        var c = CommitScanner.Find(FakeExe.Build(Hash, Time));
        Assert.Equal(Hash, c!.Hash);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 8, 59, 38, TimeSpan.FromHours(-8)), c.CommitTime);
        Assert.Equal(TimeSpan.FromHours(-8), c.CommitTime.Offset);
    }
    [Fact] public void Positive_offset() => Assert.Equal(TimeSpan.FromHours(1),
        CommitScanner.Find(FakeExe.Build("1f876ba4bf6e582a6d50e37b6ebc715f2a573137", "2026-11-19 20:55:38 +0100"))!.CommitTime.Offset);
    [Fact] public void Found_at_the_very_end() => Assert.NotNull(CommitScanner.Find(FakeExe.Build(Hash, Time, suffix: 0)));
    [Fact] public void Found_at_the_very_start() => Assert.NotNull(CommitScanner.Find(FakeExe.Build(Hash, Time, prefix: 0)));
    [Theory] [InlineData(1)] [InlineData(64)]
    public void Gap_of_1_to_64_nulls_matches(int n) => Assert.NotNull(CommitScanner.Find(FakeExe.Build(Hash, Time, nulls: n)));
    [Theory] [InlineData(0)] [InlineData(65)]
    public void Other_gaps_do_not_match(int n) => Assert.Null(CommitScanner.Find(FakeExe.Build(Hash, Time, nulls: n)));
    [Fact] public void Hash_without_time_is_ignored() => Assert.Null(CommitScanner.Find(FakeExe.Build(Hash, null)));
    [Fact] public void Uppercase_hex_is_ignored() => Assert.Null(CommitScanner.Find(FakeExe.Build(Hash.ToUpperInvariant(), Time)));
    [Fact] public void Impossible_date_is_ignored() => Assert.Null(CommitScanner.Find(FakeExe.Build(Hash, "2026-13-45 99:99:99 +0000")));
    [Fact] public void Empty_input() => Assert.Null(CommitScanner.Find(ReadOnlySpan<byte>.Empty));
    [Fact] public void Skips_a_stray_hash_and_finds_the_real_one()
    {
        byte[] bytes = [.. FakeExe.Build(new string('a', 40), null), .. FakeExe.Build(Hash, Time)];
        Assert.Equal(Hash, CommitScanner.Find(bytes)!.Hash);
    }
}
```

- [ ] **Step 4: Run them.** `dotnet test`. Expected: compile errors for the missing types.

- [ ] **Step 5: Implement** the four Core files and `FakeExe`. `CommitScanner.Find` works on bytes directly (no string conversion of the whole file); the timestamp is exactly 25 ASCII characters and must parse with `DateTimeOffset.TryParseExact("yyyy-MM-dd HH:mm:ss zzz")` after inserting the colon the format needs, or equivalent.

- [ ] **Step 6: Run them.** `dotnet test`. Expected: all pass.

- [ ] **Step 7: Commit.** First commit of the repo: include `CLAUDE.md`, `.gitignore`, `docs/`, the fixtures and this task's files. Message: `feat: scaffold solution, game definitions and commit scanner`.

---

### Task 2: Detecting the installed build

**Files:**
- Create: `AutoUpdateGenerals.Core/{InstallKind,InstalledBuild,InstallDetector}.cs`
- Test: `AutoUpdateGenerals.Tests/{TestFolder.cs,InstallDetectorTests.cs}`

**Interfaces:**
- Consumes: `GameDefinition`, `CommitScanner`, `FakeExe` (Task 1).
- Produces:
  - `enum InstallKind { NotDetected, Vanilla, Community, Unknown }`
  - `sealed record InstalledBuild(InstallKind Kind, EmbeddedCommit? Commit = null, GameKind? OtherGameFound = null)`
  - `static class InstallDetector { static InstalledBuild Detect(string? folder, GameDefinition game); }`. Never throws.
  - Test helper `sealed class TestFolder : IDisposable { string Path { get; } string Write(string name, byte[] bytes); string Touch(string name); }`: a fresh folder under the system temp path, deleted on dispose (clearing read-only attributes first).

- [ ] **Step 1: Write the failing tests.** `Hash`/`Time` as in Task 1; `G` is `GameDefinition.Generals`.

```csharp
[Theory] [InlineData(null)] [InlineData("")] [InlineData("   ")] [InlineData(@"Q:\no\such\folder")] [InlineData(@"C:\bad|path?<>")]
public void Missing_or_invalid_folder_is_NotDetected(string? folder) =>
    Assert.Equal(new InstalledBuild(InstallKind.NotDetected), InstallDetector.Detect(folder, G));

[Fact] public void Empty_folder_is_NotDetected()                  // f = new TestFolder()
    => Assert.Equal(new InstalledBuild(InstallKind.NotDetected), InstallDetector.Detect(f.Path, G));
[Fact] public void Other_games_folder_is_named()                  // f.Touch("INIZH.big")
    => Assert.Equal(new InstalledBuild(InstallKind.NotDetected, null, GameKind.ZeroHour), InstallDetector.Detect(f.Path, G));
[Fact] public void Marker_without_community_exe_is_Vanilla()      // f.Touch("INI.big"); f.Touch("Generals.exe")
    => Assert.Equal(new InstalledBuild(InstallKind.Vanilla), InstallDetector.Detect(f.Path, G));
[Fact] public void Community_exe_with_hash()                      // + f.Write("generalsv.exe", FakeExe.Build(Hash, Time))
{ var b = InstallDetector.Detect(f.Path, G); Assert.Equal(InstallKind.Community, b.Kind); Assert.Equal(Hash, b.Commit!.Hash); }
[Fact] public void Community_exe_without_hash_is_Unknown()        // + f.Write("generalsv.exe", new byte[1000])
    => Assert.Equal(new InstalledBuild(InstallKind.Unknown), InstallDetector.Detect(f.Path, G));
[Fact] public void Zero_byte_exe_is_Unknown()                     // + f.Write("generalsv.exe", [])
[Fact] public void Both_markers_present_uses_this_games()         // INI.big + INIZH.big, no exe -> Vanilla, OtherGameFound null
[Fact] public void Reads_the_exe_while_it_is_running()            // Review Focus 5
{
    // INI.big + generalsv.exe with hash; hold it open the way a running program does:
    using var held = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read);
    Assert.Equal(InstallKind.Community, InstallDetector.Detect(f.Path, G).Kind);
}
[Fact] public void Exe_that_cannot_be_read_is_Unknown()           // hold it open with FileShare.None -> Unknown, no throw
```

- [ ] **Step 2: Run them.** `dotnet test --filter "FullyQualifiedName~InstallDetectorTests"`. Expected: compile errors.

- [ ] **Step 3: Implement.** Follow the detection table in the spec. Open the exe with `FileAccess.Read` and `FileShare.ReadWrite | FileShare.Delete`. Catch `IOException`, `UnauthorizedAccessException`, `ArgumentException`, `NotSupportedException`.

- [ ] **Step 4: Run them.** Same command. Expected: all pass.

- [ ] **Step 5: Commit.** `feat: detect the installed build from a game folder`.

---

### Task 3: Releases from GitHub

**Files:**
- Create: `AutoUpdateGenerals.Core/{ReleaseAsset,Release,ReleaseParser,GitHubClient,GitHubException,ReleaseFeed}.cs`
- Test: `AutoUpdateGenerals.Tests/{StubHandler.cs,ReleaseParserTests.cs,GitHubClientTests.cs,ReleaseFeedTests.cs}`

**Interfaces:**
- Consumes: `GameKind` (Task 1); fixtures `Fixtures/releases.json` (3 releases: 12-18, 12-11, 12-04) and `Fixtures/tags.json` (4 tags: 12-18, 12-12, 12-11, 11-20; none for 12-04).
- Produces:
  - `sealed record ReleaseAsset(string Name, long Size, string Sha256, Uri DownloadUrl)`: `Sha256` is lowercase hex without the `sha256:` prefix.
  - `sealed record Release(string Tag, DateTimeOffset CommitTime, string? CommitHash, ReleaseAsset? GeneralsAsset, ReleaseAsset? ZeroHourAsset)` with `ReleaseAsset? AssetFor(GameKind kind)`. `CommitTime` is the API's `created_at`.
  - `static class ReleaseParser { static IReadOnlyList<Release> Parse(string releasesJson, string tagsJson); }`: newest first by `CommitTime`; drafts dropped; an asset is matched by exact name `GameDefinition.AssetName(tag)`; an asset with no `sha256:` digest is treated as absent. Bad JSON throws `GitHubException("GitHub sent an unexpected response.")`.
  - `sealed class GitHubException(string message, Exception? inner = null) : Exception`
  - `sealed class GitHubClient(HttpClient http) { Task<IReadOnlyList<Release>> GetReleasesAsync(CancellationToken ct = default); Task<string> GetCommitHashAsync(string tag, CancellationToken ct = default); }`
    - Base: `https://api.github.com/repos/TheSuperHackers/GeneralsGameCode/`. `GetReleasesAsync` requests `releases?per_page=100` and `tags?per_page=100` with `Accept: application/vnd.github+json`. `GetCommitHashAsync` requests `commits/<tag>` with `Accept: application/vnd.github.sha` and returns the trimmed body, which must be 40 lowercase hex characters.
    - Errors, all `GitHubException`: status 403 or 429 with header `x-ratelimit-remaining: 0` → `"GitHub rate limit reached. Try again after HH:mm."` using `x-ratelimit-reset` (Unix seconds) in local time, or `"GitHub rate limit reached. Try again later."` without it; any other non-success → `"GitHub returned an error (<code>)."`; `HttpRequestException` or a timeout → `"Could not reach GitHub."`.
  - `sealed class ReleaseFeed(GitHubClient client) { Task<IReadOnlyList<Release>> GetAsync(bool force); }`: `force: false` returns the fetch in flight, or the last successful result, or starts a fetch; `force: true` always starts one. A failed fetch is not remembered.
  - Test helper `sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler { List<HttpRequestMessage> Requests { get; } }`.

- [ ] **Step 1: Write the failing tests.**

```csharp
// ReleaseParserTests: r = ReleaseParser.Parse(fixture releases.json, fixture tags.json)
[Fact] public void Parses_the_fixtures()
{
    Assert.Equal(["weekly-2026-12-18", "weekly-2026-12-11", "weekly-2026-12-04"], r.Select(x => x.Tag));
    Assert.Equal("487357021b473bf62ee74a0e520563d074d900b4", r[0].CommitHash);
    Assert.Equal(DateTimeOffset.Parse("2026-12-17T16:59:38Z"), r[0].CommitTime);
    var g = r[0].AssetFor(GameKind.Generals)!;
    Assert.Equal(("generals-weekly-2026-12-18.zip", 31525947L, "0256850d4a2b9db7069e5e490d265280122dcf70d7b0757291fc6d17d261e97a"),
                 (g.Name, g.Size, g.Sha256));
    Assert.Equal("https://github.com/TheSuperHackers/GeneralsGameCode/releases/download/weekly-2026-12-18/generals-weekly-2026-12-18.zip",
                 g.DownloadUrl.ToString());
    Assert.Equal(33312759L, r[0].AssetFor(GameKind.ZeroHour)!.Size);
    Assert.Equal("47efd7846565904e6c9ae297ee60327fe2877258", r[1].CommitHash);
}
[Fact] public void Release_with_no_tag_entry_has_no_hash() => Assert.Null(r[2].CommitHash);
// With small inline JSON:
[Fact] public void Drafts_are_dropped()
[Fact] public void Unsorted_input_comes_back_newest_first()
[Fact] public void Release_missing_one_games_zip()            // AssetFor(ZeroHour) null, AssetFor(Generals) not null
[Fact] public void Asset_without_a_sha256_digest_is_absent()  // "digest": null, and "digest": "md5:abc"
[Fact] public void Release_with_no_assets_is_kept_with_both_assets_null()
[Theory] [InlineData("not json")] [InlineData("{}")] [InlineData("[{\"tag_name\":5}]")]
public void Bad_json_throws(string json) =>
    Assert.Equal("GitHub sent an unexpected response.", Assert.Throws<GitHubException>(() => ReleaseParser.Parse(json, "[]")).Message);

// GitHubClientTests
[Fact] public async Task GetReleases_makes_exactly_two_calls_with_the_right_headers()
{
    // stub returns the fixtures by URL
    Assert.Equal(["https://api.github.com/repos/TheSuperHackers/GeneralsGameCode/releases?per_page=100",
                  "https://api.github.com/repos/TheSuperHackers/GeneralsGameCode/tags?per_page=100"],
                 stub.Requests.Select(q => q.RequestUri!.ToString()).Order());
    Assert.All(stub.Requests, q => Assert.Equal("AutoUpdateGenerals", q.Headers.UserAgent.ToString()));
    Assert.All(stub.Requests, q => Assert.Equal("application/vnd.github+json", q.Headers.Accept.ToString()));
}
[Fact] public async Task Rate_limit_is_reported_with_its_reset_time()   // Review Focus 4: 403, x-ratelimit-remaining: 0, x-ratelimit-reset: 1797815927
    // message == $"GitHub rate limit reached. Try again after {DateTimeOffset.FromUnixTimeSeconds(1797815927).ToLocalTime():HH:mm}."
[Fact] public async Task Rate_limit_without_reset_header()              // "GitHub rate limit reached. Try again later."
[Fact] public async Task Server_error()                                 // 500 -> "GitHub returned an error (500)."
[Fact] public async Task Forbidden_that_is_not_a_rate_limit()           // 403, remaining: 12 -> "GitHub returned an error (403)."
[Fact] public async Task Network_failure()                              // stub throws HttpRequestException -> "Could not reach GitHub."
[Fact] public async Task GetCommitHash_requests_the_sha_media_type()
    // body "7cd97048734fd6dc4a26e826289fde45339b980f\n" -> returns it trimmed; URL ends "commits/weekly-2026-12-04"; Accept "application/vnd.github.sha"
[Fact] public async Task GetCommitHash_rejects_a_body_that_is_not_a_hash()   // "<html>" -> "GitHub sent an unexpected response."

// ReleaseFeedTests (stub returns the fixtures; count stub.Requests)
[Fact] public async Task Two_unforced_gets_share_one_fetch()            // 2 requests
[Fact] public async Task Concurrent_unforced_gets_share_one_fetch()     // start both before either completes -> 2 requests
[Fact] public async Task Forced_get_fetches_again()                     // 4 requests
[Fact] public async Task A_failed_fetch_is_not_remembered()             // first fetch 500 -> throws; next unforced get fetches again and succeeds
```

- [ ] **Step 2: Run them.** `dotnet test --filter "FullyQualifiedName~Release|FullyQualifiedName~GitHubClient"`. Expected: compile errors.
- [ ] **Step 3: Implement** the six Core files and `StubHandler`. Parse with `System.Text.Json`'s `JsonDocument`; set headers per request, not on the shared `HttpClient`.
- [ ] **Step 4: Run them.** Same command. Expected: all pass.
- [ ] **Step 5: Commit.** `feat: fetch and parse releases from GitHub`.

---

### Task 4: The rules

**Files:**
- Create: `AutoUpdateGenerals.Core/{Freshness,ActionKind,UpdateRules}.cs`
- Test: `AutoUpdateGenerals.Tests/UpdateRulesTests.cs`

**Interfaces:**
- Consumes: `InstalledBuild`, `InstallKind`, `EmbeddedCommit`, `Release`, `GameDefinition`.
- Produces:
  - `enum Freshness { NoReleases, NotDetected, UpToDate, NewerThanLatest, NewerAvailable }`
  - `enum ActionKind { None, Download, Install, Reinstall }`
  - `static class UpdateRules`:
    - `IReadOnlyList<Release> ForGame(IReadOnlyList<Release> releases, GameKind kind)`: those with an asset for the game, order kept.
    - `bool IsInstalled(InstalledBuild installed, Release release)`: Community, and hashes equal (both non-null).
    - `Freshness Compare(InstalledBuild installed, Release? newest)`: the spec's "Is a newer release available" table. `newest == null` → `NoReleases` unless NotDetected. When `newest.CommitHash` is null, compare commit times only: equal → `UpToDate`.
    - `string InstalledLabel(InstalledBuild installed, IReadOnlyList<Release> releases)`
    - `ActionKind ActionFor(InstalledBuild installed, Release? selected, bool zipOnDisk)`
    - `string ButtonText(ActionKind action)`: `None` and `Download` → `"Download"`, `Install` → `"Install"`, `Reinstall` → `"Re-install"`.
    - `string UninstallButtonText(int? secondsLeft)`: null → `"Uninstall"`; 3 → `"Confirm? 3..."`, likewise 2 and 1.
    - `bool CanUninstall(InstalledBuild installed)`: true for `Community` and `Unknown`.
    - `string StatusText(InstalledBuild installed, Freshness freshness)`: `NotDetected` → `"No game found"`, or `"This is a Zero Hour folder"` / `"This is a Generals folder"` when `OtherGameFound` is set; `UpToDate` → `"Up to date"`; `NewerThanLatest` → `"Newer than latest release"`; `NewerAvailable` and `NoReleases` → `""`.

- [ ] **Step 1: Write the failing tests.** Helpers: `Rel(tag, hash, "2026-12-17T16:59:38Z")` builds a `Release` with both assets; `Community(hash, time)` builds an `InstalledBuild`. `New` = weekly-2026-12-18 / `4873…00b4` / `2026-12-17T16:59:38Z`; `Old` = weekly-2026-11-20 / `1f87…3137` / `2026-11-19T19:55:38Z`.

```csharp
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
[Fact] public void Compare_uses_time_alone_when_the_release_has_no_hash()   // New with { CommitHash = null }: same time -> UpToDate, earlier -> NewerAvailable
[Fact] public void Commit_times_in_different_offsets_compare_as_instants()  // installed "2026-12-17 08:59:38 -0800" vs release 16:59:38Z, different hash -> NewerAvailable (not later)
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
[Fact] public void ButtonText_values()      // "Download", "Download", "Install", "Re-install"
[Fact] public void UninstallButtonText_values()   // null -> "Uninstall"; 3 -> "Confirm? 3..."; 2 -> "Confirm? 2..."; 1 -> "Confirm? 1..."
[Fact] public void CanUninstall_values()          // Community, Unknown true; Vanilla, NotDetected false
[Fact] public void StatusText_values()      // each string in the Produces block, including both "This is a … folder" forms
[Fact] public void ForGame_drops_releases_without_that_games_zip()
```

- [ ] **Step 2: Run them.** `dotnet test --filter "FullyQualifiedName~UpdateRulesTests"`. Expected: compile errors.
- [ ] **Step 3: Implement.** Pure functions, no I/O. The label date is `Commit.CommitTime.ToString("yyyy-MM-dd")` (the date as written in the exe, not converted).
- [ ] **Step 4: Run them.** Expected: all pass.
- [ ] **Step 5: Commit.** `feat: freshness, label and action-button rules`.

---

### Task 5: Downloading

**Files:**
- Create: `AutoUpdateGenerals.Core/{OperationPhase,OperationProgress,DownloadStore,Downloader,DownloadException}.cs`
- Test: `AutoUpdateGenerals.Tests/{ListProgress.cs,DownloadStoreTests.cs,DownloaderTests.cs}`

**Interfaces:**
- Consumes: `ReleaseAsset`, `StubHandler`, `TestFolder`.
- Produces:
  - `enum OperationPhase { Downloading, Installing }`; `readonly record struct OperationProgress(OperationPhase Phase, double Fraction)` (`Fraction` 0 to 1).
  - `sealed class DownloadStore(string rootFolder)`: `string ZipPath(string tag, ReleaseAsset asset)` = `<root>\<tag>\<asset.Name>`; `string PartPath(...)` = that plus `.part`; `bool HasZip(string tag, ReleaseAsset asset)` = file exists and its length equals `asset.Size`; `void Delete(string tag, ReleaseAsset asset)` (also removes the tag folder if empty); `void DeletePartFiles()` (every `*.part` under the root; a missing root is fine). `static Task<bool> MatchesAsync(string path, ReleaseAsset asset)`: size and SHA-256 both match.
  - `sealed class DownloadException(string message, Exception? inner = null) : Exception`
  - `sealed class Downloader(HttpClient http, DownloadStore store) { Task<string> DownloadAsync(string tag, ReleaseAsset asset, IProgress<OperationProgress>? progress, CancellationToken ct); }`: returns the zip path. If `HasZip` already, returns at once with no request. Otherwise GET `asset.DownloadUrl` (`User-Agent: AutoUpdateGenerals`, `HttpCompletionOption.ResponseHeadersRead`), stream to `PartPath`, check, rename.
    - Errors: non-success → `"Download failed (<code>)."`; `HttpRequestException` or `IOException` while reading → `"Download was interrupted."`; wrong length → `"Download did not match the size GitHub reported."`; wrong hash → `"Download did not match the checksum GitHub reported."`. In every failure and on cancellation the `.part` file is deleted. Cancellation rethrows `OperationCanceledException`.
  - Test helper `sealed class ListProgress : IProgress<OperationProgress> { List<OperationProgress> Items { get; } }` (synchronous, unlike `Progress<T>`).

- [ ] **Step 1: Write the failing tests.** `Asset(bytes)` builds a `ReleaseAsset` named `generals-t1.zip` with the true size and hash of `bytes`.

```csharp
// DownloaderTests: body = 300_000 random bytes; store over a TestFolder
[Fact] public async Task Good_download_lands_at_ZipPath()
{   // file content == body; !File.Exists(PartPath); progress.Items[^1] == new(OperationPhase.Downloading, 1.0);
    // fractions never decrease; every phase is Downloading; request User-Agent == "AutoUpdateGenerals"
}
[Fact] public async Task Existing_zip_is_reused_without_a_request()          // stub.Requests empty
[Fact] public async Task Wrong_size()        // asset with { Size = body.Length + 1 } -> message above; no zip, no .part
[Fact] public async Task Wrong_checksum()    // asset with { Sha256 = new string('0', 64) } -> message above; no zip, no .part
[Fact] public async Task Not_found()         // Review Focus 3: 404 -> "Download failed (404)."; no .part
[Fact] public async Task Connection_drops_mid_stream()   // Review Focus 3: content stream throws IOException after 100_000 bytes -> "Download was interrupted."; no .part
[Fact] public async Task Retry_after_a_dropped_connection_succeeds()         // same store, second call with a good stub -> file content == body
[Fact] public async Task Cancellation_removes_the_part_file()                // cancel from inside the stream after 100_000 bytes -> OperationCanceledException; no .part
[Fact] public async Task A_stale_part_file_is_overwritten()                  // pre-create PartPath with junk -> good download succeeds

// DownloadStoreTests
[Fact] public void HasZip_requires_the_exact_size()
[Fact] public void Delete_removes_the_zip_and_its_empty_tag_folder()
[Fact] public void DeletePartFiles_removes_only_part_files()                 // keeps a finished zip; no throw when the root does not exist
[Fact] public async Task MatchesAsync_checks_size_and_hash()
```

- [ ] **Step 2: Run them.** `dotnet test --filter "FullyQualifiedName~Download"`. Expected: compile errors.
- [ ] **Step 3: Implement.** Hash incrementally while streaming (`IncrementalHash`), 81920-byte buffer; report progress as `bytesSoFar / asset.Size`, capped at 1.
- [ ] **Step 4: Run them.** Expected: all pass.
- [ ] **Step 5: Commit.** `feat: verified downloads with progress`.

---

### Task 6: Installing

**Files:**
- Create: `AutoUpdateGenerals.Core/{RetailFiles,Installer,InstallException}.cs`
- Test: `AutoUpdateGenerals.Tests/{RetailFilesTests.cs,InstallerTests.cs}`

**Interfaces:**
- Consumes: `ReleaseAsset`, `GameDefinition`, `OperationProgress`, `DownloadStore.MatchesAsync`, `TestFolder`, `ListProgress`, `FakeExe`.
- Produces:
  - `static class RetailFiles { static bool IsRetail(string fileName); }`: true, ignoring case, for `BINKW32.DLL`, `BrowserEngine.dll`, `Game.dat`, `Generals.dat`, `Generals.exe`, `langdata.dat`, `mss32.dll`, `P2XDLL.DLL`, `patchget.dat`, `patchw32.dll`, `steam_api.dll`, `WorldBuilder.exe`, and any name ending `.big`.
  - `sealed class InstallException(string message, Exception? inner = null) : Exception`
  - `sealed class Installer { Task<IReadOnlyList<string>> InstallAsync(string zipPath, ReleaseAsset asset, string gameFolder, GameDefinition game, IProgress<OperationProgress>? progress); }`. Returns the file names it wrote. No cancellation: an install runs to the end. Order, per the spec's "Installing" steps 2 to 5:
    1. Game folder missing → `"The game folder no longer exists."`
    2. `MatchesAsync(zipPath, asset)` false → delete the zip, throw `"The downloaded file was damaged and has been removed. Download it again."`
    3. Read entry names; skip entries whose file name is empty; flatten each to `Path.GetFileName` (treat both `/` and `\` as separators). Any `IsRetail` name → `"The release contains a retail game file (<name>). Nothing was installed."`
    4. If `<gameFolder>\<game.CommunityExe>` exists and cannot be opened with `FileAccess.Write`, `FileShare.None` → `"Close the game and try again."`
    5. Unpack to a new folder under the system temp path. For each file: delete a stale `<name>.tmp` in the game folder, clear a read-only attribute on the target, copy to `<name>.tmp`, move over the target. Progress is bytes copied over total bytes, phase `Installing`, ending at exactly 1.0.
    6. Delete the temp folder, also on failure.
    7. `UnauthorizedAccessException` → `"Cannot write to the game folder. Run the app as administrator or choose a folder you can write to."`; other `IOException` → `"Install failed: <message>"`.

- [ ] **Step 1: Write the failing tests.** Helper `Zip(params (string name, byte[] bytes)[] entries)` writes a zip into a `TestFolder` and returns `(path, asset)`. `Game()` returns a `TestFolder` holding `INI.big` (bytes `[1,2,3]`), `Generals.exe` (`[4,5,6]`) and an old `generalsv.exe` (`FakeExe.Build(OldHash, OldTime)`).

```csharp
[Fact] public async Task Copies_every_entry_and_leaves_retail_files_alone()
{   // zip: generalsv.exe (new FakeExe), generalsv.pdb, DebugWindow.dll
    // returned names, sorted == ["DebugWindow.dll", "generalsv.exe", "generalsv.pdb"]
    // each target's bytes == entry bytes; INI.big == [1,2,3]; Generals.exe == [4,5,6];
    // no *.tmp in the game folder; progress.Items[^1] == new(OperationPhase.Installing, 1.0); every phase Installing
}
[Theory] [InlineData("tools/sub/extra.exe", "extra.exe")] [InlineData(@"..\..\evil.exe", "evil.exe")] [InlineData("../../evil.exe", "evil.exe")]
public async Task Paths_in_entry_names_are_flattened(string entry, string expected)
    // File.Exists(game\expected); nothing was created in the game folder's parent or grandparent
[Theory] [InlineData("generals.EXE")] [InlineData("Maps.BIG")] [InlineData("data/Game.dat")]
public async Task A_retail_name_in_the_zip_stops_the_install_before_any_write(string entry)
    // zip: generalsv.exe (new) + entry -> InstallException whose message contains Path.GetFileName(entry);
    // generalsv.exe still has the OLD bytes; INI.big and Generals.exe unchanged
[Fact] public async Task Running_game_is_reported_and_nothing_changes()      // Review Focus 5: hold generalsv.exe open with FileShare.Read
    // message == "Close the game and try again."; DebugWindow.dll was NOT created
[Fact] public async Task Read_only_target_is_replaced()                      // Review Focus 5: set FileAttributes.ReadOnly on the old exe -> new bytes land
[Fact] public async Task Stale_tmp_from_an_interrupted_install_is_removed()  // pre-create generalsv.exe.tmp -> gone afterwards
[Fact] public async Task Unrelated_tmp_files_are_kept()                      // notes.tmp stays
[Fact] public async Task Damaged_zip_is_deleted_and_nothing_is_written()     // asset with wrong Sha256 -> message above; !File.Exists(zip); old exe bytes
[Fact] public async Task Missing_game_folder()                               // "The game folder no longer exists."
[Fact] public async Task Vanilla_folder_gets_the_community_exe()             // Game() without generalsv.exe -> exe created
[Fact] public async Task Directory_entries_are_skipped()                     // an entry named "sub/" -> no error, no file named "sub"
// RetailFilesTests: every listed name in a different case is true; "generalsv.exe", "DebugWindow.dll", "guiedit.exe", "big", "INI.big.txt" are false
```

- [ ] **Step 2: Run them.** `dotnet test --filter "FullyQualifiedName~Install|FullyQualifiedName~RetailFiles"`. Expected: compile errors.
- [ ] **Step 3: Implement** per the order above.
- [ ] **Step 4: Run them.** Expected: all pass.
- [ ] **Step 5: Commit.** `feat: install a release zip into a game folder`.

---

### Task 7: Uninstalling and the Steam check

**Files:**
- Create: `AutoUpdateGenerals.Core/{CommunityFiles,InstalledFilesStore,Uninstaller,SteamCheck,SteamIntegrity,PlayTarget,GameLauncher}.cs`
- Test: `AutoUpdateGenerals.Tests/{CommunityFilesTests.cs,InstalledFilesStoreTests.cs,UninstallerTests.cs,SteamIntegrityTests.cs,GameLauncherTests.cs}`

**Interfaces:**
- Consumes: `GameDefinition`, `RetailFiles`, `InstallException`, `TestFolder`, `FakeExe`.
- Produces:
  - `static class CommunityFiles { static IReadOnlyList<string> KnownFor(GameKind kind); }`: for each base name below, the name and its `.pdb` twin (`generalsv.exe` and `generalsv.pdb`). Both games: `DebugWindow.dll`, `ParticleEditor.dll`, `guiedit.exe`, `imagepacker.exe`, `mapcachebuilder.exe`. Generals: `generalsv.exe`, `W3DViewV.exe`, `WorldBuilderV.exe`. Zero Hour: `generalszh.exe`, `W3DViewZH.exe`, `WorldBuilderZH.exe`, `wdump.exe`.
  - `sealed class InstalledFilesStore(string filePath) { IReadOnlyList<string> Get(string gameFolder); void Add(string gameFolder, IEnumerable<string> names); void Clear(string gameFolder); }`: a JSON map from folder to names. Folders compare ignoring case and a trailing `\`. `Add` unions, ignoring case. A missing, empty or corrupt file reads as empty.
  - `sealed class Uninstaller(InstalledFilesStore recorded) { IReadOnlyList<string> Uninstall(string gameFolder, GameDefinition game); }`: returns the names it deleted. Order, per the spec's "Uninstalling" steps 1 to 4:
    1. Folder missing → `InstallException("The game folder no longer exists.")`
    2. Community exe exists and cannot be opened with `FileAccess.Write`, `FileShare.None` → `InstallException("Close the game and try again.")`, nothing deleted.
    3. Candidates = `CommunityFiles.KnownFor(game.Kind)` plus `recorded.Get(gameFolder)`, minus any name where `RetailFiles.IsRetail` is true or `Path.GetFileName(name) != name`.
    4. Delete each candidate that exists and any `<name>.tmp`, clearing read-only first; `game.CommunityExe` last.
    5. `recorded.Clear(gameFolder)`.
    6. `UnauthorizedAccessException` → the same "Cannot write to the game folder…" message as `Installer`; other `IOException` → `"Uninstall failed: <message>"`.
  - `enum SteamCheck { Started, NotSteam, Failed }`
  - `sealed class SteamIntegrity(Action<string> openAddress) { static string? FindAppId(string gameFolder); SteamCheck Verify(string gameFolder); }`
    - `FindAppId`: the folder's parent must be named `common` and that folder's parent `steamapps` (ignoring case). Read each `appmanifest_*.acf` there; return the `"appid"` of the one whose `"installdir"` equals the folder's name (ignoring case). The app id must be digits only. Null otherwise, and on any I/O error.
    - `Verify`: no app id → `NotSteam`, `openAddress` not called. Otherwise call `openAddress("steam://validate/<appid>")`; if it throws → `Failed`; else `Started`.
  - `sealed record PlayTarget(string FileOrAddress, string? WorkingFolder)`
  - `static class GameLauncher { static PlayTarget? TargetFor(InstalledBuild installed, string? gameFolder, GameDefinition game); }`: the spec's "Play buttons" table. Community or Unknown → `(<folder>\<game.CommunityExe>, <folder>)`. Vanilla with a Steam app id → `("steam://rungameid/<appid>", null)`. Vanilla without → `(<folder>\Generals.exe, <folder>)`. NotDetected or a blank folder → null. It starts nothing; the App does that.

- [ ] **Step 1: Write the failing tests.** `Game()` as in Task 6, plus `generalsv.pdb`, `DebugWindow.dll`, `WorldBuilderV.exe`, `WorldBuilder.exe` (retail), `mss32.dll` (retail) and `MyReplay.rep` (unrelated). `SteamLayout(installdir, appid)` builds `<temp>\steamapps\common\<installdir>` and `<temp>\steamapps\appmanifest_<appid>.acf` containing the two tab-separated lines Steam writes (`"appid"		"2229870"` and `"installdir"		"Command and Conquer Generals"`) among others.

```csharp
// UninstallerTests
[Fact] public void Removes_community_files_and_nothing_else()
{   // returned names contain generalsv.exe, generalsv.pdb, DebugWindow.dll, WorldBuilderV.exe;
    // none of those exist afterwards; INI.big, Generals.exe, WorldBuilder.exe, mss32.dll, MyReplay.rep all still exist with their bytes
    // InstallDetector.Detect(folder, G).Kind == InstallKind.Vanilla
}
[Fact] public void Removes_names_recorded_by_earlier_installs()       // recorded.Add(folder, ["futuretool.exe"]) and the file exists -> deleted
[Fact] public void Recorded_names_are_forgotten_afterwards()          // recorded.Get(folder) is empty
[Theory] [InlineData("Generals.exe")] [InlineData("INI.big")] [InlineData("MSS32.DLL")] [InlineData(@"..\outside.txt")] [InlineData(@"sub\inner.exe")]
public void A_recorded_retail_name_or_path_is_never_deleted(string name)   // record it, create it -> still exists afterwards
[Fact] public void Running_game_is_reported_and_nothing_is_removed()  // hold generalsv.exe open with FileShare.Read
    // "Close the game and try again."; generalsv.pdb and DebugWindow.dll still exist; recorded names kept
[Fact] public void Read_only_community_file_is_removed()
[Fact] public void Stale_tmp_of_a_community_file_is_removed_and_other_tmp_kept()   // generalsv.exe.tmp gone, notes.tmp stays
[Fact] public void Zero_Hour_folder_keeps_Generals_only_names()       // game ZeroHour, a file named generalsv.exe present -> not deleted; generalszh.exe and wdump.exe deleted
[Fact] public void Vanilla_folder_is_a_no_op()                        // returns empty, no throw
[Fact] public void Missing_folder()                                   // "The game folder no longer exists."
[Fact] public void Game_exe_is_deleted_last()
    // make DebugWindow.dll undeletable by holding it open with FileShare.Read -> InstallException starting "Uninstall failed:";
    // generalsv.exe still exists, so Detect still reports Community

// CommunityFilesTests
[Fact] public void Generals_list()   // 16 names; contains "generalsv.exe", "generalsv.pdb", "W3DViewV.pdb"; does not contain "wdump.exe" or "generalszh.exe"
[Fact] public void ZeroHour_list()   // 18 names; contains "wdump.pdb", "WorldBuilderZH.exe"; does not contain "generalsv.exe"
[Fact] public void No_known_name_is_retail()   // for both games, RetailFiles.IsRetail is false for every name

// InstalledFilesStoreTests
[Fact] public void Add_unions_and_Get_ignores_case_and_trailing_backslash()
    // Add(@"C:\Games\Gen", ["a.exe"]); Add(@"c:\games\gen\", ["A.EXE", "b.dll"]) -> Get(@"C:\Games\Gen") has exactly 2 names
[Fact] public void Clear_removes_only_that_folder()
[Theory] [InlineData("")] [InlineData("{bad")] [InlineData("null")]
public void Unreadable_file_reads_as_empty_and_can_be_written_again(string content)

// SteamIntegrityTests
[Fact] public void Finds_the_app_id()
    => Assert.Equal("2229870", SteamIntegrity.FindAppId(SteamLayout("Command and Conquer Generals", "2229870")));
[Fact] public void Picks_the_manifest_whose_installdir_matches()      // two manifests in the folder -> the right id
[Fact] public void Installdir_comparison_ignores_case()
[Fact] public void Folder_outside_steamapps_common_has_no_app_id()    // a plain TestFolder -> null
[Fact] public void No_matching_manifest_has_no_app_id()
[Fact] public void Non_numeric_app_id_is_rejected()                   // manifest with "appid" "12/../x" -> null
[Fact] public void Verify_opens_the_validate_address()                // opened == ["steam://validate/2229870"]; result Started
[Fact] public void Verify_on_a_non_Steam_folder_opens_nothing()       // result NotSteam; opened is empty
[Fact] public void Verify_reports_a_launcher_failure()                // openAddress throws Win32Exception -> Failed

// GameLauncherTests (f = a TestFolder path; steam = SteamLayout("Command and Conquer Generals", "2229870"))
[Fact] public void Community_build_starts_the_community_exe()
    => Assert.Equal(new PlayTarget(Path.Combine(f, "generalsv.exe"), f), GameLauncher.TargetFor(new(InstallKind.Community, commit), f, G));
[Fact] public void Unknown_build_starts_the_community_exe()           // same target
[Fact] public void Zero_Hour_uses_its_own_exe()                       // game ZeroHour -> ...\generalszh.exe
[Fact] public void Vanilla_Steam_install_starts_through_Steam()
    => Assert.Equal(new PlayTarget("steam://rungameid/2229870", null), GameLauncher.TargetFor(new(InstallKind.Vanilla), steam, G));
[Fact] public void Community_build_in_a_Steam_folder_still_starts_the_exe()   // not the steam:// address
[Fact] public void Vanilla_outside_Steam_starts_the_retail_launcher() // (f\Generals.exe, f)
[Theory] [InlineData(null)] [InlineData("")] [InlineData("  ")]
public void No_folder_has_no_target(string? folder)                   // even with InstallKind.Community -> null
[Fact] public void Not_detected_has_no_target()
```

- [ ] **Step 2: Run them.** `dotnet test --filter "FullyQualifiedName~Uninstaller|FullyQualifiedName~CommunityFiles|FullyQualifiedName~InstalledFilesStore|FullyQualifiedName~SteamIntegrity|FullyQualifiedName~GameLauncher"`. Expected: compile errors.
- [ ] **Step 3: Implement** the seven Core files.
- [ ] **Step 4: Run them.** Expected: all pass.
- [ ] **Step 5: Commit.** `feat: uninstall community files and start the Steam integrity check`.

---

### Task 8: Download, install-and-verify, re-install and uninstall as single operations

**Files:**
- Create: `AutoUpdateGenerals.Core/{InstallOutcome,UninstallOutcome,UpdateService}.cs`
- Test: `AutoUpdateGenerals.Tests/{UpdateServiceTests.cs,LiveFactAttribute.cs,LiveSmokeTests.cs}`

**Interfaces:**
- Consumes: `GitHubClient`, `Downloader`, `DownloadStore`, `Installer`, `InstalledFilesStore`, `Uninstaller`, `SteamIntegrity`, `SteamCheck`, `InstallDetector`, `Release`, `GameDefinition`, `OperationProgress`.
- Produces:
  - `sealed record InstallOutcome(InstalledBuild Detected, bool Verified)`
  - `sealed record UninstallOutcome(InstalledBuild Detected, bool Verified, SteamCheck? Steam)`
  - `sealed class UpdateService(GitHubClient gitHub, Downloader downloader, DownloadStore store, Installer installer, InstalledFilesStore recorded, Uninstaller uninstaller, SteamIntegrity steam)`:
    - `bool HasZip(Release release, GameDefinition game)`
    - `Task DownloadAsync(Release release, GameDefinition game, IProgress<OperationProgress>? progress, CancellationToken ct)`
    - `Task<InstallOutcome> InstallAsync(Release release, GameDefinition game, string gameFolder, IProgress<OperationProgress>? progress)`: if `release.CommitHash` is null, fetch it with `GetCommitHashAsync` first (a failure propagates and nothing is installed); install; `Detect` again; `Verified` is true when the detected hash equals the release's; when verified, delete the zip. Whether verified or not, `recorded.Add(gameFolder, <names the installer returned>)`.
    - `Task<InstallOutcome> ReinstallAsync(Release release, GameDefinition game, string gameFolder, IProgress<OperationProgress>? progress, CancellationToken ct)`: `DownloadAsync` then `InstallAsync`. `ct` cancels only the download.
    - `Task<UninstallOutcome> UninstallAsync(GameDefinition game, string gameFolder)`: run `Uninstaller.Uninstall` on a background thread; `Detect` again; `Verified` is true when the result is `Vanilla`. Only when verified, call `steam.Verify(gameFolder)` and put its result in `Steam`; otherwise `Steam` is null and Steam is not started.
    - `DownloadAsync`, `InstallAsync` and `ReinstallAsync` throw `InvalidOperationException` if the release has no asset for the game.
  - `sealed class LiveFactAttribute : FactAttribute`: sets `Skip = "Set AUG_LIVE=1 to run tests that use the network."` unless that variable is `1`.

- [ ] **Step 1: Write the failing tests.** The zip holds a `generalsv.exe` built with `FakeExe.Build(H, T)`; the release's hash is `H` unless stated; the stub serves the zip at the asset URL and a hash at `commits/<tag>`.

```csharp
[Fact] public async Task Install_verifies_and_deletes_the_zip()        // zip pre-placed in the store
{   // outcome.Verified; outcome.Detected.Commit!.Hash == H; !service.HasZip(release, G)
}
[Fact] public async Task Install_that_leaves_a_different_build_is_not_verified()   // release hash = new string('d', 40) -> Verified false; zip still on disk
[Fact] public async Task Install_fetches_a_missing_hash_first()        // release.CommitHash null; stub returns H -> Verified; exactly one request, to ".../commits/<tag>"
[Fact] public async Task Install_stops_when_the_hash_cannot_be_fetched()           // stub 500 -> GitHubException; game folder's old exe bytes unchanged
[Fact] public async Task Reinstall_downloads_then_installs_in_one_call()
{   // store empty -> one request to the asset URL; outcome.Verified;
    // phases in order: one or more Downloading, then one or more Installing; last == new(OperationPhase.Installing, 1.0)
}
[Fact] public async Task Reinstall_skips_the_download_when_the_zip_is_on_disk()    // stub.Requests empty
[Fact] public async Task Reinstall_installs_nothing_when_the_download_fails()      // 404 -> DownloadException; old exe bytes unchanged
[Fact] public async Task No_asset_for_the_game()                                   // release with ZeroHourAsset null, game ZeroHour -> InvalidOperationException
[Fact] public async Task Install_records_the_names_it_wrote()                      // recorded.Get(folder) contains "generalsv.exe"
[Fact] public async Task Uninstall_verifies_then_starts_the_Steam_check()
{   // folder built with SteamLayout (Task 7) holding INI.big + community files; fake launcher collects addresses
    // outcome.Verified; outcome.Detected.Kind == InstallKind.Vanilla; outcome.Steam == SteamCheck.Started; opened == ["steam://validate/2229870"]
}
[Fact] public async Task Uninstall_of_a_non_Steam_folder()                         // plain TestFolder -> Verified; Steam == SteamCheck.NotSteam; nothing opened
[Fact] public async Task Uninstall_that_fails_does_not_start_Steam()               // exe held open -> InstallException; nothing opened
[Fact] public async Task Install_then_uninstall_returns_the_folder_to_Vanilla()    // zip includes "futuretool.exe" -> gone after uninstall; INI.big and Generals.exe bytes unchanged

// LiveSmokeTests
[LiveFact] public async Task Installs_the_newest_Generals_release_into_a_temp_folder()
{   // real HttpClient; TestFolder with an empty INI.big; store in another TestFolder;
    // newest = UpdateRules.ForGame(await client.GetReleasesAsync(), GameKind.Generals)[0];
    // outcome = await service.ReinstallAsync(newest, G, folder, null, default);
    // outcome.Verified; outcome.Detected.Commit!.Hash == newest.CommitHash; File.Exists(folder\generalsv.exe)
}
```

- [ ] **Step 2: Run them.** `dotnet test --filter "FullyQualifiedName~UpdateServiceTests"`. Expected: compile errors.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run them.** Expected: all pass; `LiveSmokeTests` reported as skipped.
- [ ] **Step 5: Run the live test once.** `$env:AUG_LIVE = '1'; dotnet test --filter "FullyQualifiedName~LiveSmokeTests"; Remove-Item Env:AUG_LIVE`. Expected: 1 passed (downloads about 31 MB). If it fails because a real release differs from what the spec records, stop and report what differs; do not weaken the test.
- [ ] **Step 6: Commit.** `feat: install-and-verify, one-click re-install and uninstall`.

---

### Task 9: Settings and startup folders

**Files:**
- Create: `AutoUpdateGenerals.Core/{Settings,SettingsStore,AppPaths,RegistryLocator,StartupFolders}.cs`
- Test: `AutoUpdateGenerals.Tests/{SettingsStoreTests.cs,StartupFoldersTests.cs}`

**Interfaces:**
- Consumes: `GameKind`, `GameDefinition`.
- Produces:
  - `sealed class Settings { string? GeneralsFolder { get; set; } string? ZeroHourFolder { get; set; } string? FolderFor(GameKind kind); void SetFolder(GameKind kind, string? folder); }`
  - `sealed class SettingsStore(string filePath) { Settings Load(); void Save(Settings settings); }`: `Load` returns a fresh `Settings` when the file is missing, empty, `null`, or not valid JSON. `Save` creates the folder and writes indented JSON.
  - `static class AppPaths { static string DefaultSettingsFile { get; } static string DownloadsFolder { get; } }`: `%AppData%\AutoUpdateGenerals\settings.json` and `%LocalAppData%\AutoUpdateGenerals\downloads`; plus `static string InstalledFilesFile { get; }` = `%LocalAppData%\AutoUpdateGenerals\installed-files.json`.
  - `static class RegistryLocator { static string? FindInstallFolder(GameDefinition game); }`: `HKLM`, `RegistryView.Registry32`, `game.RegistrySubKey`, value `InstallPath`; trailing `\` trimmed; null when missing or on any exception.
  - `static class StartupFolders { static string? Resolve(Settings settings, GameDefinition game, Func<GameDefinition, string?> registry); }`: the saved folder if it is not blank, else the registry's, else null. A saved folder that no longer exists is still returned (the row then shows `Not Detected`).

- [ ] **Step 1: Write the failing tests.**

```csharp
[Fact] public void Round_trip()                               // Save then Load: both folders equal, in a folder that did not exist before
[Fact] public void Missing_file_gives_empty_settings()
[Theory] [InlineData("")] [InlineData("null")] [InlineData("{not json")] [InlineData("[1,2]")]   // Review Focus 2
public void Unreadable_file_gives_empty_settings(string content)
    // Load() returns Settings with both folders null and does not throw; a following Save() succeeds
[Fact] public void Resolve_prefers_the_saved_folder()         // saved "D:\A", registry "C:\B" -> "D:\A"; registry func not called
[Fact] public void Resolve_falls_back_to_the_registry()       // saved null / "" / "  " -> "C:\B"
[Fact] public void Resolve_returns_null_when_neither_exists()
[Fact] public void Resolve_keeps_a_saved_folder_that_no_longer_exists()   // saved @"Q:\gone" -> @"Q:\gone"
[Fact] public void Registry_lookup_never_throws()             // FindInstallFolder for both games returns null or a string with no trailing backslash
```

- [ ] **Step 2: Run them.** `dotnet test --filter "FullyQualifiedName~Settings|FullyQualifiedName~StartupFolders"`. Expected: compile errors.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the whole suite.** `dotnet test`. Expected: all pass, 1 skipped.
- [ ] **Step 5: Commit.** `feat: settings file and startup folder lookup`.

---

### Task 10: The window: rows, checking, Browse, Re-check

**Files:**
- Create/replace: `AutoUpdateGenerals.App/{App.xaml,App.xaml.cs,MainWindow.xaml,MainWindow.xaml.cs,MainViewModel.cs,GameRowView.xaml,GameRowView.xaml.cs,GameRowViewModel.cs,ReleaseItem.cs,StatusKind.cs,AsyncCommand.cs}`
- Create: `tools/ui-check.ps1`

**Interfaces:**
- Consumes: everything in Core.
- Produces (Task 11 builds on these):
  - `enum StatusKind { Checking, NotDetected, UpToDate, NewerAvailable, Working, Ready, Error }` → dot colour grey, red, green, amber, blue, amber, red.
  - `sealed class ReleaseItem(Release release, bool isInstalled, bool isBold) { Release Release; string Text; bool IsBold; }`: `Text` is the tag, plus ` (installed)` when installed.
  - `sealed class GameRowViewModel : INotifyPropertyChanged`, constructed with `(GameDefinition game, ReleaseFeed feed, UpdateService updates, SettingsStore settingsStore, Settings settings, Func<string?> pickFolder, Action<PlayTarget> startGame)`. Bindable: `GameName`, `FolderText`, `FolderTooltip`, `Releases` (`ObservableCollection<ReleaseItem>`), `SelectedRelease`, `IsNewVersionAvailable`, `InstalledLabel`, `IsDetected`, `StatusKind`, `StatusText`, `ActionText`, `CanAct`, `IsBusy`, `Progress` (double, 0 to 1), `BrowseCommand`, `RecheckCommand`, `ActionCommand`, `UninstallCommand`, `CanUninstall`, `UninstallText`, `PlayCommand`, `CanPlay`, `PlayText`. Methods: `Task CheckAsync(bool force)`.
  - `sealed class AsyncCommand(Func<Task> run, Func<bool> canRun) : ICommand`: ignores a second click while the first is running.
  - App startup option `--settings <file>`: use that settings file instead of `AppPaths.DefaultSettingsFile`. It exists so the app can be exercised against sandbox folders.
  - Every element the owner reads or clicks has `AutomationProperties.AutomationId` `<Game>.<Part>`, with `<Game>` `Generals` or `ZeroHour` and `<Part>` one of `Folder`, `Browse`, `Releases`, `NewVersion`, `Recheck`, `Status`, `Installed`, `Action`, `Uninstall`, `Play`.

**Behaviour to build** (spec sections "The release box", "Row status", "Window", "Startup and settings"):

- Row order, left to right: game name, folder text, `Browse…`, release box, `Re-check`, status dot and text, installed label, action button, `Uninstall`. `New Version Available!` sits directly under the release box, green; when hidden it keeps its space (`Visibility.Hidden`) so rows do not jump.
- Folder text is not editable (a `TextBlock` with character ellipsis). Empty → `No folder selected`. Tooltip is the full path.
- Installed label is green when detected, red for `Not Detected`.
- `CheckAsync`: set `Checking…`; run `InstallDetector.Detect` on a background thread and show the label at once; then `feed.GetAsync(force)`; rebuild `Releases` from `UpdateRules.ForGame`; apply `Compare`, `StatusText`, `ActionFor`, `ButtonText`. The newest item is bold and `IsNewVersionAvailable` is true only when `Compare` returns `NewerAvailable`.
- Selection: newest on first load, and whenever the newest tag differs from the newest tag of the previous list; otherwise keep the selected tag if it is still listed.
- Changing the selection recomputes `ActionText` and `CanAct` only.
- A `GitHubException` → `StatusKind.Error` with its message; the installed label stays; the release box keeps its previous items.
- The release box is disabled while checking and when the game is not detected.
- `BrowseCommand`: `pickFolder()` (an `OpenFolderDialog`); on a choice, save through `SettingsStore` and `CheckAsync(force: false)`.
- `RecheckCommand`: `CheckAsync(force: true)`.
- `ActionCommand` in this task: bound, enabled by `CanAct`, does nothing yet.
- Play buttons: a row under the two game rows, right-aligned, `Play Generals` then `Play Zero Hour` (`PlayText` is `"Play " + GameName`), each bound to its row's `PlayCommand`. `CanPlay` is true when `GameLauncher.TargetFor` gives a target and the row is not busy; a disabled button is greyed out. `PlayCommand` calls `startGame(target)`; if that throws, `StatusKind.Error` with `Could not start the game.` The real `startGame` is `Process.Start` with `UseShellExecute = true` and the target's working folder.
- `UninstallCommand` in this task: bound, enabled by `CanUninstall` (`UpdateRules.CanUninstall` and the row is not busy; a disabled button is greyed out), text `Uninstall`, does nothing yet.
- Startup: `DownloadStore.DeletePartFiles()`, load settings, resolve each folder with `StartupFolders.Resolve` and `RegistryLocator.FindInstallFolder`, then both rows `CheckAsync(force: false)` at the same time (one shared fetch).
- Window: title `Generals Auto-Updater`, width 1250, minimum width 1050, height fits the content and cannot be resized vertically.
- One `HttpClient` for the app, timeout 30 seconds for API calls; the download must not be cut off by that timeout (give `Downloader` its own client with an infinite timeout).

`tools/ui-check.ps1` takes `-Exe <path>`, optional `-Settings <file>`, optional `-TimeoutSeconds` (default 60). It starts the app, waits until neither `*.Status` reads `Checking…`, prints one line per automation id as `<id> = <text>` (for `Releases`, the selected item's text; for `NewVersion`, `(hidden)` when off-screen; a disabled button gets ` (disabled)` after its text), then closes the window of the process it started. It uses `System.Windows.Automation` and stops no other process.

- [ ] **Step 1: Build the view models and window** as described.
- [ ] **Step 2: Build.** `dotnet build`. Expected: 0 warnings, 0 errors. `dotnet test`. Expected: all pass, 1 skipped.
- [ ] **Step 3: Write `tools/ui-check.ps1`.**
- [ ] **Step 4: Check against a sandbox.** Create a temp folder holding an empty `INI.big`, and a settings file whose `GeneralsFolder` is that folder and whose `ZeroHourFolder` is `Q:\none`. Run `tools/ui-check.ps1 -Exe <built exe> -Settings <that file>`. Expected lines include:

```
Generals.Installed = Vanilla
Generals.NewVersion = New Version Available!
Generals.Releases = weekly-<newest date>
Generals.Action = Download
Generals.Uninstall = Uninstall (disabled)
Generals.Play = Play Generals
Generals.Status =
ZeroHour.Installed = Not Detected
ZeroHour.Status = No game found
ZeroHour.NewVersion = (hidden)
ZeroHour.Action = Download (disabled)
ZeroHour.Uninstall = Uninstall (disabled)
ZeroHour.Play = Play Zero Hour (disabled)
```

- [ ] **Step 5: Check against the real folders, read-only.** Run `tools/ui-check.ps1 -Exe <built exe>` with no `-Settings`. This only reads the game folders. Expected: each `*.Folder` shows the Steam install path and each `*.Installed` shows a `weekly-…` name. Record the output in your report. Do not click anything.
- [ ] **Step 6: Commit.** `feat: main window with per-game rows and release list`.

---

### Task 11: Download, install, re-install, uninstall, the progress fill, closing, and CLAUDE.md

**Files:**
- Modify: `AutoUpdateGenerals.App/{GameRowViewModel.cs,GameRowView.xaml,MainWindow.xaml.cs,MainViewModel.cs}`, `tools/ui-check.ps1`, `CLAUDE.md`

**Interfaces:**
- Consumes: Task 10's view model and automation ids; `UpdateService`; `OperationProgress`.
- Produces: `tools/ui-check.ps1` gains `-Click <automationId>` (invoke that button once the first check has finished), `-Confirm` (half a second after the click, check the button now reads `Confirm? …` and invoke it again), `-Select "<id>=<text>"` (before clicking, choose the release-box item whose text starts with `<text>`) and `-WaitFor "<id>=<text>"` (after clicking, wait until that element reads that text, then print all lines).

**Behaviour to build** (spec sections "The action button", "Downloading", "Installing", "Uninstalling", "The release box", "Window"):

- `ActionCommand` runs what `UpdateRules.ActionFor` says for the selected release:
  - `Download` → `UpdateService.DownloadAsync`; on success status `Ready to install` (`StatusKind.Ready`), button `Install`.
  - `Install` → `UpdateService.InstallAsync`.
  - `Reinstall` → `UpdateService.ReinstallAsync`, one click, no stop in between.
- While running: `IsBusy` true; release box, `Browse…`, `Re-check` and the action button disabled; `StatusKind.Working`; status `Downloading 62%` or `Installing 40%` (whole percent); `Progress` follows the fraction and restarts from 0 when the phase changes. Raise property changes only when the whole percent changes.
- After an install: use `InstallOutcome.Detected` to refresh the label, the `(installed)` mark, bold, `New Version Available!`, status and button, without another GitHub fetch. Not verified → `StatusKind.Error`, `Install could not be verified`, button `Install`.
- `DownloadException`, `InstallException`, `GitHubException` → `StatusKind.Error` with the message; `Progress` back to 0; the button returns to what the rules say for the current state. `OperationCanceledException` → no error shown.
- `UninstallCommand`, no message box. First click: start a countdown; `UninstallText` shows `UpdateRules.UninstallButtonText(3)`, then 2, then 1, one second each, then back to `Uninstall` with nothing done. A click during the countdown confirms. The countdown also ends when the row becomes busy, is re-checked, or its folder changes. On confirming: `IsBusy`, status `Uninstalling…`, `UpdateService.UninstallAsync`, then refresh the row from `UninstallOutcome.Detected` as after an install. Status text by outcome: not verified → `Uninstall could not be verified` (`StatusKind.Error`); `SteamCheck.Started` → `Please wait for Steam to finish verifying files`; `NotSteam` → `The mod has been removed, you will need to reinstall Vanilla files manually.`; `Failed` → `Removed, but Steam could not be started. Verify the game files in Steam yourself.` (`StatusKind.Error`). That text stays until the next check. No progress fill.
- The real launcher passed to `SteamIntegrity` is `Process.Start` with `UseShellExecute = true`.
- When not busy, `Progress` is 0 and the box looks like a normal white drop-down.
- **The fill:** restyle the release box so a green rectangle grows from its left edge behind the selected text, as wide as `Progress` × the box's width. The text must stay dark and readable while the box is disabled (the default disabled look greys it out; the new template must not). Bold still applies to the newest item in the closed box and in the list.
- **Closing:** cancel running downloads (their `.part` files go). If a row is installing, hold the window open until it finishes, then close.

- [ ] **Step 1: Implement** the above.
- [ ] **Step 2: Build and test.** `dotnet build` then `dotnet test`. Expected: 0 warnings, all pass, 1 skipped.
- [ ] **Step 3: Extend `tools/ui-check.ps1`** with `-Click` and `-WaitFor`.
- [ ] **Step 4: Full flow against a sandbox** (downloads about 31 MB, twice). Same sandbox and settings file as Task 10 Step 4.
  1. `-Click Generals.Action -WaitFor "Generals.Action=Install"`. Expected: `Generals.Status = Ready to install`.
  2. Again with `-WaitFor "Generals.Action=Re-install"` (the zip is on disk, so the button starts as `Install`). Expected: `Generals.Installed = weekly-<newest date>`, `Generals.Status = Up to date`, `Generals.NewVersion = (hidden)`, `Generals.Releases = weekly-<newest date> (installed)`; the sandbox holds `generalsv.exe` and still holds the empty `INI.big`.
  3. Again with `-Click Generals.Action -WaitFor "Generals.Status=Up to date"` to exercise `Re-install` end to end. Expected: same lines as step 2.
  4. `-Click Generals.Uninstall -Confirm -WaitFor "Generals.Installed=Vanilla"`. Expected: `Generals.Status = The mod has been removed, you will need to reinstall Vanilla files manually.`, `Generals.NewVersion = New Version Available!`, `Generals.Action = Download`, `Generals.Uninstall = Uninstall (disabled)`; the sandbox holds `INI.big` and no `generalsv.exe`, `.pdb` or tool exe. Steam must not open.
  5. Start the app by hand on the sandbox (after re-installing with step 3), invoke `Generals.Uninstall` once and do not confirm: its text reads `Confirm? 3...`, `Confirm? 2...`, `Confirm? 1...` at one-second steps and then `Uninstall`, and the community files are still there.
  6. While step 1 or 3 is downloading, capture the window to a PNG and look at it: the release box shows a partial green fill with readable dark text. Keep the PNG path in your report.
- [ ] **Step 5: Real folders, read-only.** `tools/ui-check.ps1 -Exe <built exe>` with no other arguments. Expected: both rows show their installed `weekly-…` build and an enabled `Uninstall`. Do not click anything.
- [ ] **Step 6: Update `CLAUDE.md`.** Delete the "Status" section. Rename "Planned layout" to "Layout" and "Planned commands" to "Commands", and replace the commands with the ones that were actually run, including the single-test filter, the live test (`AUG_LIVE=1`), `--settings <file>`, and `tools/ui-check.ps1` with its switches. Keep the facts and rules sections; correct anything the build proved wrong.
- [ ] **Step 7: Commit.** `feat: download, install, re-install and uninstall with in-box progress`.

---

### Task 12: The real run (controlling session only)

The owner allowed this on 2026-12-20: "run the real thing with Steam", then "a real download of an old version, then the latest". It writes to the real game folders and starts Steam's integrity check. A subagent must not do it. Do Generals completely first; do Zero Hour only if Generals went as expected.

**Files:** none changed, unless a defect is found; a defect goes back through a task with a test.

For each game, with `<G>` as `Generals` then `ZeroHour`, using the default settings (the real folders):

- [ ] **Step 1: Record the starting state.** `tools/ui-check.ps1 -Exe <built exe>`. Note `<G>.Installed`, and list the game folder's files with sizes and dates.
- [ ] **Step 2: Uninstall.** `-Click <G>.Uninstall -Confirm -WaitFor "<G>.Installed=Vanilla"`. Expected: `<G>.Status = Please wait for Steam to finish verifying files`; Steam opens its verification for that game; no community file from `CommunityFiles.KnownFor` is left in the folder; every retail file from Step 1 is still there with the same size.
- [ ] **Step 3: Wait for Steam.** Poll `appmanifest_<appid>.acf` in the `steamapps` folder until `"StateFlags"` reads `4` again (it changes while Steam verifies), or two minutes pass with it at `4` throughout. Then list the folder again: retail files present, no community files.
- [ ] **Step 4: An old release.** `-Select "<G>.Releases=weekly-2026-11-20" -Click <G>.Action -WaitFor "<G>.Action=Install"`, then `-Select "<G>.Releases=weekly-2026-11-20" -Click <G>.Action -WaitFor "<G>.Installed=weekly-2026-11-20"`. Expected: `<G>.NewVersion = New Version Available!`, the newest release still listed above it.
- [ ] **Step 5: The latest.** Select nothing (the newest is selected at startup): `-Click <G>.Action -WaitFor "<G>.Action=Install"`, then `-Click <G>.Action -WaitFor "<G>.Status=Up to date"`. Expected: `<G>.Installed = weekly-<newest date>`, `<G>.NewVersion = (hidden)`, `<G>.Action = Re-install`.
- [ ] **Step 6: Report** each step's output to the owner as it happened, including anything that did not match.
