using System;
using System.Globalization;
using System.Text;
using Cedar.Core.Internal.Consts;

namespace Cedar.Types;

public sealed record CedarDuration(long Value) : CedarValue
{
    private static readonly (string Unit, long Milliseconds)[] OrderedUnits =
    [
        ("d", CedarConsts.MillisPerDay),
        ("h", CedarConsts.MillisPerHour),
        ("m", CedarConsts.MillisPerMinute),
        ("s", CedarConsts.MillisPerSecond),
        ("ms", 1)
    ];

    public static CedarDuration Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length <= 1)
        {
            throw new FormatException("Duration values must include at least one quantity and unit.");
        }

        int index = 0;
        bool negative = false;
        ulong limit = long.MaxValue;
        if (value[index] == '-')
        {
            negative = true;
            limit++;
            index++;
        }

        ulong total = 0;
        int unitIndex = 0;

        while (index < value.Length)
        {
            if (!char.IsAsciiDigit(value[index]))
            {
                throw new FormatException("Expected a numeric quantity before the unit.");
            }

            ulong quantity = 0;
            while (index < value.Length && char.IsAsciiDigit(value[index]))
            {
                ulong digit = (ulong)(value[index] - '0');
                if (quantity > (limit - digit) / 10)
                {
                    throw new FormatException("Duration value overflows the valid int64 range.");
                }

                quantity = (quantity * 10) + digit;
                index++;
            }

            string unit = ReadUnit(value, ref index);
            int nextUnitIndex = FindUnitIndex(unit, unitIndex);
            if (nextUnitIndex < 0)
            {
                throw new FormatException($"Unexpected duration unit '{unit}'.");
            }

            unitIndex = nextUnitIndex + 1;
            ulong millis = (ulong)OrderedUnits[nextUnitIndex].Milliseconds;
            if (quantity > limit / millis)
            {
                throw new FormatException("Duration value overflows the valid int64 range.");
            }

            ulong product = quantity * millis;
            if (total > limit - product)
            {
                throw new FormatException("Duration value overflows the valid int64 range.");
            }

            total += product;
        }

        return negative
            ? new CedarDuration(unchecked((long)(0UL - total)))
            : new CedarDuration((long)total);
    }

    public long ToDays()
    {
        return Value / CedarConsts.MillisPerDay;
    }

    public long ToHours()
    {
        return Value / CedarConsts.MillisPerHour;
    }

    public long ToMinutes()
    {
        return Value / CedarConsts.MillisPerMinute;
    }

    public long ToSeconds()
    {
        return Value / CedarConsts.MillisPerSecond;
    }

    public long ToMilliseconds()
    {
        return Value;
    }

    public TimeSpan ToTimeSpan()
    {
        const long MaxMilliseconds = long.MaxValue / TimeSpan.TicksPerMillisecond;
        const long MinMilliseconds = long.MinValue / TimeSpan.TicksPerMillisecond;

        if (Value is > MaxMilliseconds or < MinMilliseconds)
        {
            throw new OverflowException("Duration value is outside the range representable by TimeSpan.");
        }

        return TimeSpan.FromTicks(checked(Value * TimeSpan.TicksPerMillisecond));
    }

    public static CedarDuration FromTimeSpan(TimeSpan value)
    {
        return new CedarDuration((long)value.TotalMilliseconds);
    }

    public override string MarshalCedar()
    {
        return "duration(\"" + FormatValue() + "\")";
    }

    public override int GetHashCode()
    {
        return CedarHash.ForInt64(nameof(CedarDuration), Value);
    }

    private static int FindUnitIndex(string unit, int start)
    {
        for (int index = start; index < OrderedUnits.Length; index++)
        {
            if (OrderedUnits[index].Unit == unit)
            {
                return index;
            }
        }

        return -1;
    }

    private static string ReadUnit(string value, ref int index)
    {
        if (index >= value.Length)
        {
            throw new FormatException("Duration values must end with a unit.");
        }

        return value[index] switch
        {
            'd' => ConsumeSingleCharacterUnit("d", ref index),
            'h' => ConsumeSingleCharacterUnit("h", ref index),
            's' => ConsumeSingleCharacterUnit("s", ref index),
            'm' when index + 1 < value.Length && value[index + 1] == 's' => ConsumeMillisecondsUnit(ref index),
            'm' => ConsumeSingleCharacterUnit("m", ref index),
            _ => throw new FormatException($"Unexpected character '{value[index]}'.")
        };
    }

    private static string ConsumeSingleCharacterUnit(string unit, ref int index)
    {
        index++;
        return unit;
    }

    private static string ConsumeMillisecondsUnit(ref int index)
    {
        index += 2;
        return "ms";
    }

    private string FormatValue()
    {
        if (Value == 0)
        {
            return "0ms";
        }

        StringBuilder builder = new();
        ulong remaining = unchecked((ulong)Value);

        if (Value < 0)
        {
            builder.Append('-');
            remaining = unchecked(0UL - remaining);
        }

        foreach ((string unit, long milliseconds) in OrderedUnits)
        {
            ulong millis = (ulong)milliseconds;
            ulong quantity = remaining / millis;
            if (quantity > 0)
            {
                builder.Append(quantity.ToString(CultureInfo.InvariantCulture));
                builder.Append(unit);
            }

            remaining %= millis;
        }

        return builder.ToString();
    }
}
