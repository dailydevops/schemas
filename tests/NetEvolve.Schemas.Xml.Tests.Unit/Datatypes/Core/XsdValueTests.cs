namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Core;

using System;
using System.Globalization;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;
using NetEvolve.Schemas.Xml.Datatypes.Strings;

public class XsdValueTests
{
    [Test]
    public async Task Default_IsNone()
    {
        var value = default(XsdValue);

        await Assert.That(value.Kind).IsEqualTo(XsdValueKind.None);
        await Assert.That(value.TryGetBoolean(out _)).IsFalse();
        await Assert.That(value.TryGetInteger(out _)).IsFalse();
        await Assert.That(value.TryGetString(out _)).IsFalse();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Boolean_RoundTrips(bool input)
    {
        var value = XsdValue.From(input);

        await Assert.That(value.Kind).IsEqualTo(XsdValueKind.Boolean);
        await Assert.That(value.TryGetBoolean(out var output)).IsTrue();
        await Assert.That(output).IsEqualTo(input);
        await Assert.That(value.TryGetDouble(out _)).IsFalse();
    }

    [Test]
    public async Task Double_PreservesNegativeZeroAndNaN()
    {
        var negativeZero = XsdValue.From(-0.0);
        var nan = XsdValue.From(double.NaN);

        await Assert.That(negativeZero.TryGetDouble(out var z)).IsTrue();
        await Assert.That(double.IsNegative(z)).IsTrue();
        await Assert.That(nan.TryGetDouble(out var n)).IsTrue();
        await Assert.That(double.IsNaN(n)).IsTrue();
    }

    [Test]
    public async Task Single_RoundTripsAndIsNotADouble()
    {
        var value = XsdValue.From(1.5f);

        await Assert.That(value.Kind).IsEqualTo(XsdValueKind.Single);
        await Assert.That(value.TryGetSingle(out var output)).IsTrue();
        await Assert.That(output).IsEqualTo(1.5f);
        await Assert.That(value.TryGetDouble(out _)).IsFalse();
    }

    [Test]
    [Arguments("0")]
    [Arguments("-9223372036854775808")]
    [Arguments("9223372036854775807")]
    [Arguments("9223372036854775808")]
    [Arguments("-123456789012345678901234567890")]
    public async Task Integer_RoundTripsInlineAndBeyondLong(string text)
    {
        var input = new XsdInteger(BigInteger.Parse(text, CultureInfo.InvariantCulture));

        var value = XsdValue.From(input);

        await Assert.That(value.Kind).IsEqualTo(XsdValueKind.Integer);
        await Assert.That(value.TryGetInteger(out var output)).IsTrue();
        await Assert.That(output).IsEqualTo(input);
    }

    [Test]
    [Arguments("0")]
    [Arguments("12.50")]
    [Arguments("-0.000123")]
    [Arguments("123456789012345678901234567890.123456789")]
    public async Task Decimal_RoundTripsInlineAndBeyondLong(string text)
    {
        var input = XsdDecimal.Parse(text).Value;

        var value = XsdValue.From(input);

        await Assert.That(value.Kind).IsEqualTo(XsdValueKind.Decimal);
        await Assert.That(value.TryGetDecimal(out var output)).IsTrue();
        await Assert.That(output).IsEqualTo(input);
    }

    [Test]
    public async Task DateTimeDurationBinary_RoundTrip()
    {
        var dateTime = XsdDateTime.Parse("2024-02-29T12:30:00Z", XsdDateTimeKind.DateTime, XsdVersion.V11).Value;
        var duration = XsdDuration.Parse("P1Y2M3DT4H5M6.5S").Value;
        var binary = XsdBinary.Parse("0A0B", BinaryKind.HexBinary).Value;

        await Assert.That(XsdValue.From(dateTime).TryGetDateTime(out var d)).IsTrue();
        await Assert.That(d).IsEqualTo(dateTime);
        await Assert.That(XsdValue.From(duration).TryGetDuration(out var u)).IsTrue();
        await Assert.That(u).IsEqualTo(duration);
        await Assert.That(XsdValue.From(binary).TryGetBinary(out var b)).IsTrue();
        await Assert.That(b).IsEqualTo(binary);
        await Assert.That(XsdValue.From(dateTime).Kind).IsEqualTo(XsdValueKind.DateTime);
        await Assert.That(XsdValue.From(duration).Kind).IsEqualTo(XsdValueKind.Duration);
        await Assert.That(XsdValue.From(binary).Kind).IsEqualTo(XsdValueKind.Binary);
        await Assert.That(XsdValue.From(duration).TryGetDateTime(out _)).IsFalse();
    }

    [Test]
    public async Task RangeKinds_RoundTrip()
    {
        var text = new TextRange(3, 4);
        var str = new XsdString(new TextRange(1, 2), WhitespaceMode.Collapse);
        var list = new XsdList(new TextRange(0, 9), 3);
        var union = new XsdUnion(new TextRange(0, 5), 2);

        await Assert.That(XsdValue.From(text).TryGetText(out var t)).IsTrue();
        await Assert.That(t).IsEqualTo(text);
        await Assert.That(XsdValue.From(str).TryGetString(out var s)).IsTrue();
        await Assert.That(s).IsEqualTo(str);
        await Assert.That(XsdValue.From(list).TryGetList(out var l)).IsTrue();
        await Assert.That(l).IsEqualTo(list);
        await Assert.That(XsdValue.From(union).TryGetUnion(out var u)).IsTrue();
        await Assert.That(u).IsEqualTo(union);
        await Assert.That(XsdValue.From(union).TryGetList(out _)).IsFalse();
    }

    [Test]
    public async Task Equality_IsStructuralOnKindAndContent()
    {
        var a = XsdValue.From(new XsdInteger(7));
        var b = XsdValue.From(new XsdInteger(7));
        var c = XsdValue.From(new XsdInteger(8));
        var big1 = XsdValue.From(new XsdInteger(BigInteger.Pow(10, 30)));
        var big2 = XsdValue.From(new XsdInteger(BigInteger.Pow(10, 30)));

        await Assert.That(a == b).IsTrue();
        await Assert.That(a != c).IsTrue();
        await Assert.That(a.GetHashCode()).IsEqualTo(b.GetHashCode());
        await Assert.That(big1.Equals((object)big2)).IsTrue();
        await Assert.That(big1.GetHashCode()).IsEqualTo(big2.GetHashCode());
        await Assert.That(a.Equals(XsdValue.From(7.0))).IsFalse();
        await Assert.That(a.Equals("7")).IsFalse();
        await Assert.That(a.Equals(null)).IsFalse();
    }
}
