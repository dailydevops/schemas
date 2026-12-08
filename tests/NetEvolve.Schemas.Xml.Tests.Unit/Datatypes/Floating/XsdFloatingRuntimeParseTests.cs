namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Floating;

using System;
using System.Globalization;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>Forms outside the 64-bit fast path give the same bits as the exact stack-buffer rounding (#1225).</summary>
public class XsdFloatingRuntimeParseTests
{
    private static readonly string[] _forms =
    [
        "-1.7976931348623157E308",
        "1.7976931348623157E308",
        "1.7976931348623159E308",
        "1.7976931348623158E308",
        "4.9E-324",
        "2.4703282292062327E-324",
        "2.4703282292062328E-324",
        "-2.4703282292062328E-324",
        "2.2250738585072011E-308",
        "9007199254740993E0",
        "9007199254740993E100",
        "9007199254740993E-100",
        "3.4028235E38",
        "3.4028236E38",
        "1.17549435E-38",
        "1.4E-45",
        "7.0064923216240854E-46",
        "16777217E30",
        "-0.0000000000000000000000000000001E-300",
        "1E1000000",
        "-1E-1000000",
        "1E99999999999",
        "123456789012345678901234567890E-10",
        ".5E300",
        "5.E300",
        "+1.5E-200",
    ];

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Forms_outside_the_fast_path_match_the_exact_rounding(bool isSingle)
    {
        foreach (var form in _forms)
        {
            var expected = Reference(form, isSingle);
            var actual = isSingle
                ? XsdFloatingPoint.ParseSingle(form.AsSpan(), XsdVersion.V11).Value
                : XsdFloatingPoint.ParseDouble(form.AsSpan(), XsdVersion.V11).Value;

            await Assert
                .That(BitConverter.DoubleToInt64Bits(isSingle ? (double)(float)actual : actual))
                .IsEqualTo(BitConverter.DoubleToInt64Bits(isSingle ? (double)(float)expected : expected));
        }
    }

    // The exact reference: digits and exponent from the literal, rounded by the stack-buffer rounding.
    private static double Reference(string form, bool isSingle)
    {
        var negative = form[0] == '-';
        var text = form.TrimStart('+', '-');
        var split = text.IndexOfAny(['e', 'E']);
        var mantissa = split < 0 ? text : text[..split];
        var exponent =
            split < 0
                ? 0L
                : long.Parse(text[(split + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        exponent = Math.Clamp(exponent, -1_000_000, 1_000_000);

        var point = mantissa.IndexOf('.', StringComparison.Ordinal);
        var digits = point < 0 ? mantissa : mantissa.Remove(point, 1);
        if (point >= 0)
        {
            exponent -= mantissa.Length - point - 1;
        }

        var trimmed = digits.TrimStart('0');
        if (trimmed.Length == 0)
        {
            return negative ? -0.0 : 0.0;
        }

        var bytes = new byte[trimmed.Length];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(trimmed[i] - '0');
        }

        var magnitude = BoundedBinaryFloat.Round(bytes, (int)exponent, isSingle);
        return negative ? -magnitude : magnitude;
    }
}
