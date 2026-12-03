namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Casting.Core;

/// <summary>The canonical form of a decimal written into a buffer: the same text as <see cref="XsdDecimal.ToString"/>.</summary>
public class DecimalTextTests
{
    private static XsdDecimal Parse(string lexical) => XsdDecimal.Parse(lexical.AsSpan()).Value;

    private static string Format(XsdDecimal value, int size)
    {
        Span<char> buffer = stackalloc char[Math.Max(size, 1)];
        return DecimalText.Format(value, buffer.Slice(0, size)).ToString();
    }

    [Test]
    [Arguments("0")]
    [Arguments("0.000")]
    [Arguments("1")]
    [Arguments("-1")]
    [Arguments("42")]
    [Arguments("-42.5")]
    [Arguments("12.456")]
    [Arguments("0.5")]
    [Arguments("-0.05")]
    [Arguments("0.000123")]
    [Arguments("1200")]
    [Arguments("-1200000")]
    [Arguments("100000000000")]
    [Arguments("18446744073709551615")]
    [Arguments("-18446744073709551615")]
    [Arguments("1.8446744073709551615")]
    [Arguments("0.00000000000000000000000001")]
    public async Task Format_InBuffer_IsTheCanonicalForm(string lexical)
    {
        var value = Parse(lexical);

        await Assert.That(Format(value, 64)).IsEqualTo(value.ToString());
    }

    [Test]
    public async Task Format_BeyondSixtyFourBits_FallsBackToTheString()
    {
        var value = Parse("1234567890123456789012345678901234567890.5");

        await Assert.That(Format(value, 64)).IsEqualTo(value.ToString());
    }

    [Test]
    [Arguments("0", 0)]
    [Arguments("1", 0)]
    [Arguments("-1", 1)]
    [Arguments("0.5", 2)]
    [Arguments("-0.05", 4)]
    [Arguments("12.456", 5)]
    [Arguments("1200", 3)]
    [Arguments("-1200000", 7)]
    public async Task Format_BufferTooSmall_FallsBackToTheString(string lexical, int size)
    {
        var value = Parse(lexical);

        await Assert.That(Format(value, size)).IsEqualTo(value.ToString());
    }

    [Test]
    [Arguments(100)]
    [Arguments(-100)]
    public async Task Format_LongerThanTheBuffer_FallsBackToTheString(int scale)
    {
        var value = new XsdDecimal(BigInteger.One, scale);
        var text = Format(value, 64);

        await Assert.That(text).IsEqualTo(value.ToString());
        await Assert.That(text.Length).IsGreaterThan(64);
    }
}
