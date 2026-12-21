using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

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

    static byte[] Ascii(string s) => System.Text.Encoding.ASCII.GetBytes(s);
    static byte[] Nuls(int n) => new byte[n];

    [Fact] public void Finds_the_commit_in_the_real_release_layout()
    {
        var c = CommitScanner.Find(FakeExe.BuildLikeRelease(Hash, Time));
        Assert.Equal(Hash, c!.Hash);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 8, 59, 38, TimeSpan.FromHours(-8)), c.CommitTime);
    }
    [Fact] public void Real_layout_of_the_older_build() => Assert.NotNull(CommitScanner.Find(
        FakeExe.BuildLikeRelease("1f876ba4bf6e582a6d50e37b6ebc715f2a573137", "2026-11-19 20:55:38 +0100")));
    [Fact] public void Gap_with_a_hex_run_that_is_not_a_prefix_of_the_hash_does_not_match() =>
        Assert.Null(CommitScanner.Find([.. Ascii(Hash), .. Nuls(4), .. Ascii("abcdef0"), 0, .. Ascii(Time)]));
    [Fact] public void Gap_with_other_bytes_does_not_match() =>
        Assert.Null(CommitScanner.Find([.. Ascii(Hash), .. Nuls(2), .. Ascii("xyz"), .. Nuls(2), .. Ascii(Time)]));
    [Fact] public void Gap_must_end_with_a_nul() =>
        Assert.Null(CommitScanner.Find([.. Ascii(Hash), .. Nuls(4), .. Ascii(Hash[..7]), .. Ascii(Time)]));
}
