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
}
