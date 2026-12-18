using System;
using Cedar.Tests.TestSupport;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Types;

public sealed class CedarDurationTests
{
    [Fact]
    public void ConstructorStoresMilliseconds()
    {
        CedarDuration value = new(42);

        Assert.Equal(42, value.Value);
    }

    [Theory]
    [InlineData("1h", "1h")]
    [InlineData("60m", "1h")]
    [InlineData("3600s", "1h")]
    [InlineData("3600000ms", "1h")]
    [InlineData("24h", "1d")]
    [InlineData("36h", "1d12h")]
    [InlineData("1d12h", "1d12h")]
    [InlineData("1d11h60m", "1d12h")]
    [InlineData("1d11h59m60s", "1d12h")]
    [InlineData("1d11h59m59s1000ms", "1d12h")]
    [InlineData("60s60000ms", "2m")]
    [InlineData("62m", "1h2m")]
    [InlineData("2m3600s", "1h2m")]
    [InlineData("-1h", "-1h")]
    [InlineData("-60m", "-1h")]
    [InlineData("-3600s", "-1h")]
    [InlineData("-3600000ms", "-1h")]
    [InlineData("-24h", "-1d")]
    [InlineData("-36h", "-1d12h")]
    [InlineData("-1d12h", "-1d12h")]
    [InlineData("-1d11h60m", "-1d12h")]
    [InlineData("-1d11h59m60s", "-1d12h")]
    [InlineData("-1d11h59m59s1000ms", "-1d12h")]
    [InlineData("-60s60000ms", "-2m")]
    [InlineData("-62m", "-1h2m")]
    [InlineData("-2m3600s", "-1h2m")]
    [InlineData("2147483648ms", "24d20h31m23s648ms")]
    [InlineData("106751991167d7h12m55s807ms", "106751991167d7h12m55s807ms")]
    [InlineData("-106751991167d7h12m55s807ms", "-106751991167d7h12m55s807ms")]
    [InlineData("-106751991167d7h12m55s808ms", "-106751991167d7h12m55s808ms")]
    [InlineData("-9223372036854775807ms", "-106751991167d7h12m55s807ms")]
    [InlineData("-9223372036854775808ms", "-106751991167d7h12m55s808ms")]
    public void ParseProducesCanonicalString(string input, string expected)
    {
        CedarAssert.CedarText(CedarDuration.Parse(input), "duration(\"" + expected + "\")");
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("h")]
    [InlineData("3")]
    [InlineData("-m")]
    [InlineData("-1t")]
    [InlineData("-1h1h")]
    [InlineData("-3h3")]
    [InlineData("3h-1m")]
    [InlineData("3h1m   ")]
    [InlineData("999999999999999999999ms")]
    public void ParseRejectsInvalidInputs(string input)
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse(input));
    }

    [Fact]
    public void ParseAcceptsSingleUnit()
    {
        CedarAssert.CedarText(CedarDuration.Parse("1h"), "duration(\"1h\")");
    }

    [Fact]
    public void ParseCollapsesEquivalentUnits()
    {
        CedarAssert.CedarText(CedarDuration.Parse("60m"), "duration(\"1h\")");
    }

    [Fact]
    public void ParseAcceptsNegativeDurations()
    {
        CedarAssert.CedarText(CedarDuration.Parse("-36h"), "duration(\"-1d12h\")");
    }

    [Fact]
    public void ZeroFormatsAsMilliseconds()
    {
        CedarAssert.CedarText(new CedarDuration(0), "duration(\"0ms\")");
    }

    [Fact]
    public void UnitAccessorsReturnTruncatedValues()
    {
        CedarDuration duration = CedarDuration.Parse("1d2h31m43s17ms");

        Assert.Equal(1, duration.ToDays());
        Assert.Equal(26, duration.ToHours());
        Assert.Equal(1591, duration.ToMinutes());
        Assert.Equal(95503, duration.ToSeconds());
        Assert.Equal(95_503_017, duration.ToMilliseconds());
    }

    [Fact]
    public void FromTimeSpanCreatesFromMilliseconds()
    {
        CedarDuration result = CedarDuration.FromTimeSpan(TimeSpan.FromMilliseconds(1000));

        Assert.Equal(new CedarDuration(1000), result);
    }

    [Fact]
    public void FromTimeSpanRoundTripsWithToTimeSpan()
    {
        CedarDuration original = new(42);

        CedarDuration roundTripped = CedarDuration.FromTimeSpan(original.ToTimeSpan());

        Assert.Equal(original, roundTripped);
    }

    [Fact]
    public void ToTimeSpanReturnsNativeRepresentation()
    {
        CedarDuration value = CedarDuration.Parse("42ms");

        Assert.Equal(TimeSpan.FromMilliseconds(42), value.ToTimeSpan());
    }

    [Fact]
    public void ToTimeSpanThrowsOnPositiveOverflow()
    {
        long overflowMilliseconds = (long.MaxValue / TimeSpan.TicksPerMillisecond) + 1;
        CedarDuration value = new(overflowMilliseconds);

        Assert.Throws<OverflowException>(() => value.ToTimeSpan());
    }

    [Fact]
    public void ToTimeSpanThrowsOnNegativeOverflow()
    {
        long underflowMilliseconds = (long.MinValue / TimeSpan.TicksPerMillisecond) - 1;
        CedarDuration value = new(underflowMilliseconds);

        Assert.Throws<OverflowException>(() => value.ToTimeSpan());
    }

    [Fact]
    public void ParseRejectsEmptyInput()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse(""));
    }

    [Fact]
    public void ParseRejectsUnexpectedUnitOrder()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("1h1h"));
    }

    [Fact]
    public void ParseRejectsMissingTrailingUnit()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("3h3"));
    }

    [Fact]
    public void ParseRejectsDuplicateMillisecondsUnit()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("3600ms30ms"));
    }

    [Fact]
    public void ParseRejectsSmallUnitBeforeLargeUnit()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("36ms30h"));
    }

    [Fact]
    public void ParseRejectsEmbeddedNegativeSign()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("3h-1m"));
    }

    [Fact]
    public void ParseRejectsTrailingWhitespace()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("3h1m   "));
    }

    [Fact]
    public void EqualValuesAreEqual()
    {
        CedarAssert.Equal(new CedarDuration(3_600_000), CedarDuration.Parse("60m"));
    }

    [Fact]
    public void DifferentValuesAreNotEqual()
    {
        CedarAssert.NotEqual(new CedarDuration(1), new CedarDuration(2));
    }

    [Fact]
    public void DifferentValueTypesAreNotEqual()
    {
        CedarAssert.NotEqual(new CedarDuration(0), new CedarBool(false));
    }

    [Fact]
    public void HashCodeIsStable()
    {
        CedarAssert.HashStable(CedarDuration.Parse("42ms"));
    }

    [Fact]
    public void MarshalCedarFormatsMillisecondDuration()
    {
        CedarAssert.CedarText(new CedarDuration(42), "duration(\"42ms\")");
    }

    [Theory]
    [InlineData(long.MaxValue, "duration(\"106751991167d7h12m55s807ms\")")]
    [InlineData(-long.MaxValue, "duration(\"-106751991167d7h12m55s807ms\")")]
    [InlineData(long.MinValue, "duration(\"-106751991167d7h12m55s808ms\")")]
    public void MarshalCedarFormatsExtremeDurations(long value, string expected)
    {
        CedarAssert.CedarText(new CedarDuration(value), expected);
    }

    [Fact]
    public void JsonRoundTripUsesDurationExtension()
    {
        CedarDuration expected = CedarDuration.Parse("42ms");

        string json = CedarJson.SerializeData(expected);
        ICedarData actual = CedarJson.DeserializeData(json);

        Assert.Equal("{\"__extn\":{\"fn\":\"duration\",\"arg\":\"42ms\"}}", json);
        CedarAssert.Equal(expected, Assert.IsType<CedarDuration>(actual));
    }

    [Fact]
    public void JsonRoundTripSupportsMinDuration()
    {
        CedarDuration expected = new(long.MinValue);

        string json = CedarJson.SerializeData(expected);
        ICedarData actual = CedarJson.DeserializeData(json);

        Assert.Equal("{\"__extn\":{\"fn\":\"duration\",\"arg\":\"-106751991167d7h12m55s808ms\"}}", json);
        CedarAssert.Equal(expected, Assert.IsType<CedarDuration>(actual));
    }

    [Fact]
    public void ParseRejectsDigitAccumulationOverflow()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("99999999999999999999ms"));
    }

    [Fact]
    public void ParseRejectsUnitMultiplicationOverflow()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("106751991168d"));
    }

    [Fact]
    public void ParseRejectsTotalAccumulationOverflow()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("106751991167d8h"));
    }

    [Fact]
    public void ParseAcceptsMaxValidDuration()
    {
        CedarDuration duration = CedarDuration.Parse("106751991167d7h12m55s807ms");

        Assert.Equal(long.MaxValue, duration.Value);
    }

    [Fact]
    public void ParseAcceptsMinValidDuration()
    {
        CedarDuration duration = CedarDuration.Parse("-106751991167d7h12m55s808ms");

        Assert.Equal(long.MinValue, duration.Value);
    }

    [Fact]
    public void ParseAcceptsMinValidMilliseconds()
    {
        CedarDuration duration = CedarDuration.Parse("-9223372036854775808ms");

        Assert.Equal(long.MinValue, duration.Value);
    }

    [Fact]
    public void ParseAcceptsValueExceedingInt32Max()
    {
        CedarDuration duration = CedarDuration.Parse("2147483648ms");

        Assert.Equal(2_147_483_648L, duration.Value);
    }

    [Fact]
    public void ParseRejectsExactInt64MaxPlusOne()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("9223372036854775808ms"));
    }

    [Fact]
    public void ParseRejectsTotalAccumulationOverflowAtBoundary()
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse("106751991167d7h12m55s808ms"));
    }

    [Theory]
    [InlineData("-106751991167d7h12m55s809ms")]
    [InlineData("-106751991168d")]
    [InlineData("-9223372036854775809ms")]
    [InlineData("-9223372036854775s809ms")]
    public void ParseRejectsNegativeOverflow(string input)
    {
        Assert.Throws<FormatException>(() => CedarDuration.Parse(input));
    }
}
