using System.Globalization;
using System.Text;

namespace AutoUpdateGenerals.Core;

/// <summary>
/// Finds the git commit hash and commit time that community builds embed in their exe:
/// 40 lowercase hex characters, a gap of 1 to 64 bytes, then "yyyy-MM-dd HH:mm:ss +hhmm".
/// The gap starts and ends with NUL and holds only NULs and lowercase hex runs that are prefixes of the hash
/// (real releases put the 7-character short hash there).
/// </summary>
public static class CommitScanner
{
    const int HashLength = 40;
    const int TimeLength = 25;
    const int MaxGap = 64;

    public static EmbeddedCommit? Find(ReadOnlySpan<byte> exeBytes)
    {
        for (int i = 0; i + HashLength + 1 + TimeLength <= exeBytes.Length; i++)
        {
            if (!IsLowerHex(exeBytes.Slice(i, HashLength))) continue;

            var hash = exeBytes.Slice(i, HashLength);
            int pos = i + HashLength;
            for (int gap = 1; gap <= MaxGap && pos + gap + TimeLength <= exeBytes.Length; gap++)
            {
                if (!IsValidGap(exeBytes.Slice(pos, gap), hash)) continue;
                if (!TryParseTime(exeBytes.Slice(pos + gap, TimeLength), out var time)) continue;
                return new EmbeddedCommit(Encoding.ASCII.GetString(hash), time);
            }
        }
        return null;
    }

    static bool IsValidGap(ReadOnlySpan<byte> gap, ReadOnlySpan<byte> hash)
    {
        if (gap[0] != 0 || gap[^1] != 0) return false;
        int run = 0;
        for (int k = 0; k <= gap.Length; k++)
        {
            if (k < gap.Length && gap[k] != 0)
            {
                if (!IsLowerHex(gap.Slice(k, 1))) return false;
                continue;
            }

            if (k > run && !hash.StartsWith(gap.Slice(run, k - run))) return false;
            run = k + 1;
        }
        return true;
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
