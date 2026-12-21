using System.Globalization;
using System.Text;

namespace AutoUpdateGenerals.Core;

/// <summary>
/// Finds the git commit hash and commit time that community builds embed in their exe:
/// 40 lowercase hex characters, 1 to 64 NUL bytes, then "yyyy-MM-dd HH:mm:ss +hhmm".
/// </summary>
public static class CommitScanner
{
    const int HashLength = 40;
    const int TimeLength = 25;
    const int MaxNulls = 64;

    public static EmbeddedCommit? Find(ReadOnlySpan<byte> exeBytes)
    {
        for (int i = 0; i + HashLength + 1 + TimeLength <= exeBytes.Length; i++)
        {
            if (!IsLowerHex(exeBytes.Slice(i, HashLength))) continue;

            int pos = i + HashLength;
            int nulls = 0;
            while (pos + nulls < exeBytes.Length && exeBytes[pos + nulls] == 0) nulls++;
            if (nulls is < 1 or > MaxNulls) continue;

            int timeStart = pos + nulls;
            if (timeStart + TimeLength > exeBytes.Length) continue;
            if (!TryParseTime(exeBytes.Slice(timeStart, TimeLength), out var time)) continue;

            return new EmbeddedCommit(Encoding.ASCII.GetString(exeBytes.Slice(i, HashLength)), time);
        }
        return null;
    }

    static bool IsLowerHex(ReadOnlySpan<byte> bytes)
    {
        foreach (byte b in bytes)
            if (!((b >= (byte)'0' && b <= (byte)'9') || (b >= (byte)'a' && b <= (byte)'f'))) return false;
        return true;
    }

    static bool TryParseTime(ReadOnlySpan<byte> bytes, out DateTimeOffset time)
    {
        time = default;
        foreach (byte b in bytes)
            if (b is < 0x20 or > 0x7E) return false;

        // "yyyy-MM-dd HH:mm:ss +hhmm" -> "yyyy-MM-dd HH:mm:ss +hh:mm" (the zzz format needs the colon)
        string s = Encoding.ASCII.GetString(bytes);
        string withColon = string.Concat(s.AsSpan(0, 23), ":", s.AsSpan(23, 2));
        return DateTimeOffset.TryParseExact(withColon, "yyyy-MM-dd HH:mm:ss zzz",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
    }
}
