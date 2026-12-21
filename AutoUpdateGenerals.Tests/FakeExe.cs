using System.Text;

namespace AutoUpdateGenerals.Tests;

public static class FakeExe
{
    public static byte[] Build(string? hash, string? time, int nulls = 12, int prefix = 100, int suffix = 50)
    {
        var bytes = new List<byte>();
        bytes.AddRange(Enumerable.Repeat((byte)0x90, prefix));
        if (hash is not null) bytes.AddRange(Encoding.ASCII.GetBytes(hash));
        bytes.AddRange(new byte[nulls]);
        if (time is not null) bytes.AddRange(Encoding.ASCII.GetBytes(time));
        bytes.AddRange(Enumerable.Repeat((byte)0x90, suffix));
        return [.. bytes];
    }

    /// <summary>The layout real releases use: hash, 4 NULs, short hash, NUL, time, 3 NULs, author name, NUL.</summary>
    public static byte[] BuildLikeRelease(string hash, string time, int prefix = 100, int suffix = 50)
    {
        var bytes = new List<byte>();
        bytes.AddRange(Enumerable.Repeat((byte)0x90, prefix));
        bytes.AddRange(Encoding.ASCII.GetBytes(hash));
        bytes.AddRange(new byte[4]);
        bytes.AddRange(Encoding.ASCII.GetBytes(hash[..7]));
        bytes.Add(0);
        bytes.AddRange(Encoding.ASCII.GetBytes(time));
        bytes.AddRange(new byte[3]);
        bytes.AddRange(Encoding.ASCII.GetBytes("Bobby Battista"));
        bytes.Add(0);
        bytes.AddRange(Enumerable.Repeat((byte)0x90, suffix));
        return [.. bytes];
    }
}
