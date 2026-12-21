using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class SafeFileNameTests
{
    [Theory]
    [InlineData("generalsv.exe")] [InlineData("DebugWindow.dll")] [InlineData("a b.txt")] [InlineData("x.tar.gz")]
    public void Plain_names_are_accepted(string name) => Assert.True(SafeFileName.IsPlain(name));

    [Theory]
    [InlineData("")] [InlineData(" ")] [InlineData(".")] [InlineData("..")]
    [InlineData("Generals.exe.")] [InlineData("Generals.exe ")] [InlineData("Generals.exe:x")] [InlineData("INI.big::$DATA")]
    [InlineData("C:evil.exe")] [InlineData("a/b.exe")] [InlineData("a\\b.exe")] [InlineData("GENERA~1.EXE")]
    [InlineData("NUL")] [InlineData("nul.txt")] [InlineData("COM1")] [InlineData("aux.dll")] [InlineData("LPT9.exe")]
    [InlineData("a*b")] [InlineData("a?b")] [InlineData("a\tb")]
    public void Unsafe_names_are_rejected(string name) => Assert.False(SafeFileName.IsPlain(name));

    [Fact]
    public void Null_is_rejected() => Assert.False(SafeFileName.IsPlain(null));
}
