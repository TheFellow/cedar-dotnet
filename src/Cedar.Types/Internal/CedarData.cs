using System;
using System.Collections.Generic;

namespace Cedar.Types.Internal;

internal static class CedarData
{
    public static void EnsureSupported(ICedarData value)
    {
        _ = value switch
        {
            CedarValue => value,
            EntityUid => value,
            _ => throw new ArgumentException($"Unsupported Cedar data type: {value.GetType().FullName}", nameof(value))
        };
    }

    public static int GetHashCode(ICedarData value)
    {
        EnsureSupported(value);
        return value.GetHashCode();
    }

    public static string MarshalCedar(ICedarData value)
    {
        EnsureSupported(value);
        return value.MarshalCedar();
    }

    public static bool Equals(ICedarData? left, ICedarData? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    public static int CompareCanonical(ICedarData left, ICedarData right)
    {
        int hashComparison = GetHashCode(left).CompareTo(GetHashCode(right));
        if (hashComparison != 0)
        {
            return hashComparison;
        }

        return StringComparer.Ordinal.Compare(MarshalCedar(left), MarshalCedar(right));
    }

    public static int CompareKeys(CedarString left, CedarString right)
    {
        return CompareCodePoints(left.Value, right.Value);
    }

    internal static int CompareCodePoints(string left, string right)
    {
        int length = Math.Min(left.Length, right.Length);
        for (int index = 0; index < length; index++)
        {
            char leftCharacter = left[index];
            char rightCharacter = right[index];
            if (leftCharacter != rightCharacter)
            {
                return FixUp(leftCharacter).CompareTo(FixUp(rightCharacter));
            }
        }

        return left.Length.CompareTo(right.Length);
    }

    public static IReadOnlyList<ICedarData> SortValues(IEnumerable<ICedarData> values)
    {
        List<ICedarData> sorted = [.. values];
        sorted.Sort(CompareCanonical);
        return sorted;
    }

    private static int FixUp(char character)
    {
        // Move surrogate code units above U+E000-U+FFFF so ordinal comparison at
        // the first differing UTF-16 unit has the same order as Unicode code points.
        return character >= 0xE000 ? character - 0x800 : character >= 0xD800 ? character + 0x2000 : character;
    }
}
