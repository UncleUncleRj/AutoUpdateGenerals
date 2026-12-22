using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class AppVersionTests
{
    [Theory]
    [InlineData("v1.0.0", 1, 0, 0)]
    [InlineData("1.2.3", 1, 2, 3)]
    [InlineData("v10.0.12", 10, 0, 12)]
    public void Good_tags_parse(string tag, int major, int minor, int patch)
    {
        Assert.True(AppVersion.TryParseTag(tag, out var v));
        Assert.Equal(new Version(major, minor, patch), v);
    }

    [Theory]
    [InlineData("v1.2")]
    [InlineData("v1.2.3.4")]
    [InlineData("latest")]
    [InlineData("v1.2.3-beta")]
    [InlineData("")]
    [InlineData("v-1.0.0")]
    public void Other_tags_do_not_parse(string tag) => Assert.False(AppVersion.TryParseTag(tag, out _));

    [Fact]
    public void IsNewer_compares_major_minor_patch_only()
    {
        Assert.True(AppVersion.IsNewer(new Version(1, 1, 0), new Version(1, 0, 0)));
        Assert.False(AppVersion.IsNewer(new Version(1, 0, 0), new Version(1, 0, 0, 0)));
        Assert.False(AppVersion.IsNewer(new Version(1, 0, 0), new Version(1, 0)));
        Assert.False(AppVersion.IsNewer(new Version(0, 9, 9), new Version(1, 0, 0)));
    }

    [Fact]
    public void Display_shows_three_numbers() => Assert.Equal("1.1.0", AppVersion.Display(new Version(1, 1, 0, 0)));
}
