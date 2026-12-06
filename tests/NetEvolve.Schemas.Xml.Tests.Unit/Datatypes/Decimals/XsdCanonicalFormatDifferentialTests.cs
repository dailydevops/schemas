namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Decimals;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;

public class XsdCanonicalFormatDifferentialTests
{
    private static readonly string[] DecimalForms =
    [
        "0",
        "7",
        "-7",
        "1234.56",
        "-1234.56",
        "0.5",
        "0.000123",
        "-0.000123",
        "1500",
        "1000000000000",
        "12345.6789",
        "-1234567890123456789.0123456789",
        "18446744073709551615",
        "18446744073709551616",
        "-18446744073709551616.5",
        "123456789012345678901234567890.5",
        "0.0000000000000000000000000000000000000000001",
        "100000000000000000000000000000000000000000000",
        "123456789012345678901234567890123456789012345678901234567890.123456789",
    ];

    [Test]
    public async Task DecimalToString_MatchesReferenceCharacterForCharacter()
    {
        foreach (var lexical in DecimalForms)
        {
            var value = XsdDecimal.Parse(lexical.AsSpan()).Value;
            _ = await Assert.That(value.ToString()).IsEqualTo(ReferenceDecimal(value));
        }

        foreach (var (mantissa, scale) in new[] { (5L, -3), (5L, 3), (-5L, 45), (12L, -45), (1L, 41) })
        {
            var value = new XsdDecimal(new BigInteger(mantissa), scale);
            _ = await Assert.That(value.ToString()).IsEqualTo(ReferenceDecimal(value));
        }
    }

    [Test]
    public async Task DecimalTryFormat_WritesTheCanonicalForm()
    {
        foreach (var lexical in DecimalForms)
        {
            var value = XsdDecimal.Parse(lexical.AsSpan()).Value;
            var expected = ReferenceDecimal(value);
            var buffer = new char[expected.Length + 8];
            var ok = value.TryFormat(buffer, out var written);
            _ = await Assert.That(ok).IsTrue();
            _ = await Assert.That(new string(buffer, 0, written)).IsEqualTo(expected);
        }
    }

    [Test]
    public async Task DecimalTryFormat_TooSmallDestination_ReturnsFalseAndWritesNothing()
    {
        foreach (var lexical in DecimalForms)
        {
            var value = XsdDecimal.Parse(lexical.AsSpan()).Value;
            var expected = ReferenceDecimal(value);
            var buffer = new char[expected.Length - 1];
            var ok = value.TryFormat(buffer, out var written);
            _ = await Assert.That(ok).IsFalse();
            _ = await Assert.That(written).IsEqualTo(0);
        }
    }

    [Test]
    [Arguments("2024-05-17T13:45:30Z", XsdDateTimeKind.DateTime)]
    [Arguments("2024-01-01T00:00:00", XsdDateTimeKind.DateTime)]
    [Arguments("2024-05-17T13:45:30.1234567+05:30", XsdDateTimeKind.DateTime)]
    [Arguments("-0044-03-15T01:02:03.5-02:00", XsdDateTimeKind.DateTime)]
    [Arguments("12345-03-15T01:02:03.000000001Z", XsdDateTimeKind.DateTime)]
    [Arguments(
        "2024-05-17T13:45:30." + "123456789012345678901234567890123456789012345678901234567890",
        XsdDateTimeKind.DateTime
    )]
    [Arguments("2024-05-17", XsdDateTimeKind.Date)]
    [Arguments("2024-05-17+01:00", XsdDateTimeKind.Date)]
    [Arguments("13:45:30.25Z", XsdDateTimeKind.Time)]
    [Arguments("00:00:09", XsdDateTimeKind.Time)]
    [Arguments("2024", XsdDateTimeKind.GYear)]
    [Arguments("2024-05Z", XsdDateTimeKind.GYearMonth)]
    [Arguments("--05", XsdDateTimeKind.GMonth)]
    [Arguments("--05-17", XsdDateTimeKind.GMonthDay)]
    [Arguments("---17", XsdDateTimeKind.GDay)]
    public async Task DateTimeToString_MatchesReference(string lexical, XsdDateTimeKind kind)
    {
        var result = XsdDateTime.Parse(lexical.AsSpan(), kind, XsdVersion.V11);
        _ = await Assert.That(result.Success).IsTrue();
        _ = await Assert.That(result.Value.ToString()).IsEqualTo(ReferenceDateTime(result.Value));
    }

    [Test]
    [Arguments("P0D")]
    [Arguments("PT0S")]
    [Arguments("P1Y2M")]
    [Arguments("-P1Y2M")]
    [Arguments("P3DT4H5M6S")]
    [Arguments("PT1.5S")]
    [Arguments("-PT0.000001S")]
    [Arguments("P1DT0.25S")]
    [Arguments("PT36000S")]
    [Arguments("PT59.999999999999999999S")]
    [Arguments("P99999999999999999DT23H59M59.123456789012345678901234567890S")]
    [Arguments("PT10000000000000000S")]
    public async Task DurationToString_MatchesReference(string lexical)
    {
        var result = XsdDuration.Parse(lexical.AsSpan());
        _ = await Assert.That(result.Success).IsTrue();
        _ = await Assert
            .That(result.Value.ToString())
            .IsEqualTo(ReferenceDuration(result.Value, DurationKind.Duration));
        _ = await Assert
            .That(result.Value.ToString(DurationKind.YearMonth))
            .IsEqualTo(ReferenceDuration(result.Value, DurationKind.YearMonth));
    }

    private static string ReferenceDecimal(XsdDecimal value)
    {
        if (value.Sign == 0)
        {
            return "0";
        }

        var scale = value.Scale;
        var digits = BigInteger.Abs(value.Mantissa).ToString(CultureInfo.InvariantCulture);
        var builder = new StringBuilder();
        if (value.Sign < 0)
        {
            _ = builder.Append('-');
        }

        if (scale <= 0)
        {
            _ = builder.Append(digits).Append('0', -scale);
        }
        else if (scale < digits.Length)
        {
            _ = builder
                .Append(digits, 0, digits.Length - scale)
                .Append('.')
                .Append(digits, digits.Length - scale, scale);
        }
        else
        {
            _ = builder.Append("0.").Append('0', scale - digits.Length).Append(digits);
        }

        return builder.ToString();
    }

    private static string ReferenceDateTime(XsdDateTime v)
    {
        var b = new StringBuilder();
        static StringBuilder Two(StringBuilder s, int n) =>
            s.Append((char)('0' + (n / 10))).Append((char)('0' + (n % 10)));
        var kind = v.Kind;
        if (kind >= XsdDateTimeKind.GMonth)
        {
            _ = b.Append(kind == XsdDateTimeKind.GDay ? "---" : "--");
            if (kind != XsdDateTimeKind.GDay)
            {
                _ = Two(b, v.Month);
            }

            if (kind == XsdDateTimeKind.GMonthDay)
            {
                _ = b.Append('-');
            }

            if (kind != XsdDateTimeKind.GMonth)
            {
                _ = Two(b, v.Day);
            }
        }
        else if (kind != XsdDateTimeKind.Time)
        {
            if (v.Year < 0)
            {
                _ = b.Append('-');
            }

            var year = Math.Abs(v.Year).ToString(CultureInfo.InvariantCulture);
            _ = b.Append('0', Math.Max(0, 4 - year.Length)).Append(year);
            if (kind != XsdDateTimeKind.GYear)
            {
                _ = Two(b.Append('-'), v.Month);
            }

            if (kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Date)
            {
                _ = Two(b.Append('-'), v.Day);
            }

            if (kind == XsdDateTimeKind.DateTime)
            {
                _ = b.Append('T');
            }
        }

        if (kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Time)
        {
            _ = Two(b, v.Hour).Append(':');
            _ = Two(b, v.Minute).Append(':');
            var second = v.Second.ToString();
            var fraction = v.Second.FractionDigits;
            var whole = second.Length - (fraction > 0 ? fraction + 1 : 0);
            _ = b.Append('0', whole == 1 ? 1 : 0).Append(second);
        }

        if (v.TimezoneOffsetMinutes is { } offset)
        {
            if (offset == 0)
            {
                _ = b.Append('Z');
            }
            else
            {
                var m = Math.Abs(offset);
                _ = b.Append(offset < 0 ? '-' : '+');
                _ = Two(b, m / 60).Append(':');
                _ = Two(b, m % 60);
            }
        }

        return b.ToString();
    }

    private static string ReferenceDuration(XsdDuration d, DurationKind kind)
    {
        var b = new StringBuilder();
        if (d.Months < 0 || d.Seconds.Sign < 0)
        {
            _ = b.Append('-');
        }

        _ = b.Append('P');
        static void Part(StringBuilder s, BigInteger n, char c)
        {
            if (!n.IsZero)
            {
                _ = s.Append(n.ToString(CultureInfo.InvariantCulture)).Append(c);
            }
        }

        var months = Math.Abs(d.Months);
        Part(b, months / 12, 'Y');
        Part(b, months % 12, 'M');
        var mantissa = BigInteger.Abs(d.Seconds.Mantissa);
        var scale = d.Seconds.Scale;
        var fraction = string.Empty;
        BigInteger whole;
        if (scale <= 0)
        {
            whole = mantissa * BigInteger.Pow(10, -scale);
        }
        else
        {
            whole = BigInteger.DivRem(mantissa, BigInteger.Pow(10, scale), out var remainder);
            fraction = remainder.ToString(CultureInfo.InvariantCulture).PadLeft(scale, '0');
        }

        var days = BigInteger.DivRem(whole, 86400, out var rest);
        Part(b, days, 'D');
        var ds = (int)rest;
        if (ds > 0 || fraction.Length > 0)
        {
            _ = b.Append('T');
            Part(b, ds / 3600, 'H');
            Part(b, ds % 3600 / 60, 'M');
            var s = ds % 60;
            if (s > 0 || fraction.Length > 0)
            {
                _ = b.Append(s.ToString(CultureInfo.InvariantCulture));
                if (fraction.Length > 0)
                {
                    _ = b.Append('.').Append(fraction);
                }

                _ = b.Append('S');
            }
        }

        if (b[b.Length - 1] == 'P')
        {
            _ = b.Append(kind == DurationKind.YearMonth ? "0M" : "T0S");
        }

        return b.ToString();
    }
}
