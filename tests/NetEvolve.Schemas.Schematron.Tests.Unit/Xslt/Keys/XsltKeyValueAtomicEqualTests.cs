namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Keys;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Under the <c>xslt4</c> binding keys compare as <c>fn:atomic-equal</c> does (XSLT 4.0 draft, "xsl:key" and "Incompatibilities with
/// XSLT 3.0"): numbers by their exact value, NaN equal to itself, and a date or time value with a time zone never equal to one without.
/// Without the switch the XSLT 3.0 keys are unchanged.
/// </summary>
public class XsltKeyValueAtomicEqualTests
{
    private static string Key(XdmItem item, bool atomicEqual)
    {
        var status = XsltKeyValue.TryGetKey(in item, false, out var key, atomicEqual);

        return status == XsltKeyValueStatus.Ok ? key : status.ToString();
    }

    private static XdmItem Decimal(string lexical) => XdmItem.FromDecimal(XsdDecimal.Parse(lexical.AsSpan()).Value);

    private static XdmItem Moment(string lexical, XsdDateTimeKind kind) =>
        XdmItem.FromTemporal(XsdDateTime.Parse(lexical.AsSpan(), kind, XsdVersion.V10).Value);

    [Test]
    public async Task AtomicEqual_ADecimalAndTheDoubleNearestToIt_AreDifferentKeys() =>
        await Assert.That(Key(Decimal("0.1"), true)).IsNotEqualTo(Key(XdmItem.FromDouble(0.1), true));

    [Test]
    public async Task Legacy_ADecimalAndTheDoubleNearestToIt_AreOneKey() =>
        await Assert.That(Key(Decimal("0.1"), false)).IsEqualTo(Key(XdmItem.FromDouble(0.1), false));

    [Test]
    public async Task AtomicEqual_ADecimalBeyondTheDoublePrecision_IsDifferentFromItsNeighbor() =>
        await Assert.That(Key(Decimal("9007199254740993"), true)).IsNotEqualTo(Key(Decimal("9007199254740992"), true));

    [Test]
    public async Task AtomicEqual_ADecimalBeyondTheDoublePrecision_IsDifferentFromTheDouble() =>
        await Assert
            .That(Key(Decimal("9007199254740993"), true))
            .IsNotEqualTo(Key(XdmItem.FromDouble(9007199254740992d), true));

    [Test]
    public async Task Legacy_ADecimalBeyondTheDoublePrecision_IsOneKeyWithTheDouble() =>
        await Assert
            .That(Key(Decimal("9007199254740993"), false))
            .IsEqualTo(Key(XdmItem.FromDouble(9007199254740992d), false));

    [Test]
    [Arguments("1", "1")]
    [Arguments("2.5", "2.5")]
    [Arguments("0", "0")]
    public async Task AtomicEqual_ValuesThatAreEqualByMagnitude_AreOneKey(string decimalText, string doubleText) =>
        await Assert
            .That(Key(Decimal(decimalText), true))
            .IsEqualTo(
                Key(
                    XdmItem.FromDouble(double.Parse(doubleText, System.Globalization.CultureInfo.InvariantCulture)),
                    true
                )
            );

    [Test]
    public async Task AtomicEqual_IntegerDecimalFloatAndDoubleOfOneValue_AreOneKey()
    {
        var expected = Key(XdmItem.FromInteger(3), true);

        await Assert.That(Key(Decimal("3.0"), true)).IsEqualTo(expected);
        await Assert.That(Key(XdmItem.FromFloat(3f), true)).IsEqualTo(expected);
        await Assert.That(Key(XdmItem.FromDouble(3d), true)).IsEqualTo(expected);
    }

    [Test]
    public async Task AtomicEqual_FloatAndDoubleOfTheSameFloat_AreOneKey() =>
        await Assert.That(Key(XdmItem.FromFloat(0.1f), true)).IsEqualTo(Key(XdmItem.FromDouble((double)0.1f), true));

    [Test]
    public async Task AtomicEqual_PositiveAndNegativeZero_AreOneKey() =>
        await Assert.That(Key(XdmItem.FromDouble(-0d), true)).IsEqualTo(Key(XdmItem.FromInteger(0), true));

    [Test]
    public async Task AtomicEqual_NaN_IsAKeyThatEqualsItself()
    {
        var first = Key(XdmItem.FromDouble(double.NaN), true);

        await Assert.That(first).IsNotEqualTo(XsltKeyValueStatus.NeverEqual.ToString());
        await Assert.That(Key(XdmItem.FromFloat(float.NaN), true)).IsEqualTo(first);
    }

    [Test]
    public async Task Legacy_NaN_NeverEquals() =>
        await Assert
            .That(Key(XdmItem.FromDouble(double.NaN), false))
            .IsEqualTo(XsltKeyValueStatus.NeverEqual.ToString());

    [Test]
    public async Task AtomicEqual_InfinitiesAreTheirOwnKeys_AndNotTheLargestNumber()
    {
        var positive = Key(XdmItem.FromDouble(double.PositiveInfinity), true);
        var negative = Key(XdmItem.FromDouble(double.NegativeInfinity), true);

        await Assert.That(positive).IsNotEqualTo(negative);
        await Assert.That(positive).IsNotEqualTo(Key(XdmItem.FromDouble(double.MaxValue), true));
        await Assert.That(Key(XdmItem.FromFloat(float.PositiveInfinity), true)).IsEqualTo(positive);
    }

    [Test]
    public async Task AtomicEqual_AStringAndANumber_AreDifferentKeys() =>
        await Assert.That(Key(XdmItem.FromString("1"), true)).IsNotEqualTo(Key(XdmItem.FromInteger(1), true));

    [Test]
    public async Task AtomicEqual_ADateTimeWithAndWithoutATimeZone_AreDifferentKeys() =>
        await Assert
            .That(Key(Moment("2020-01-01T10:00:00Z", XsdDateTimeKind.DateTime), true))
            .IsNotEqualTo(Key(Moment("2020-01-01T10:00:00", XsdDateTimeKind.DateTime), true));

    [Test]
    public async Task Legacy_ADateTimeWithAndWithoutATimeZone_AreOneKeyInUtc() =>
        await Assert
            .That(Key(Moment("2020-01-01T10:00:00Z", XsdDateTimeKind.DateTime), false))
            .IsEqualTo(Key(Moment("2020-01-01T10:00:00", XsdDateTimeKind.DateTime), false));

    [Test]
    public async Task AtomicEqual_ADateWithAndWithoutATimeZone_AreDifferentKeys() =>
        await Assert
            .That(Key(Moment("2020-01-01Z", XsdDateTimeKind.Date), true))
            .IsNotEqualTo(Key(Moment("2020-01-01", XsdDateTimeKind.Date), true));

    [Test]
    public async Task AtomicEqual_TwoDateTimesWithDifferentOffsetsOnOneInstant_AreOneKey() =>
        await Assert
            .That(Key(Moment("2020-01-01T10:00:00+02:00", XsdDateTimeKind.DateTime), true))
            .IsEqualTo(Key(Moment("2020-01-01T08:00:00Z", XsdDateTimeKind.DateTime), true));

    [Test]
    public async Task AtomicEqual_TwoDateTimesWithoutATimeZone_AreOneKeyWhenEqual() =>
        await Assert
            .That(Key(Moment("2020-01-01T10:00:00", XsdDateTimeKind.DateTime), true))
            .IsEqualTo(Key(Moment("2020-01-01T10:00:00", XsdDateTimeKind.DateTime), true));

    [Test]
    public async Task AtomicEqual_ADateAndADateTime_AreDifferentKeys() =>
        await Assert
            .That(Key(Moment("2020-01-01Z", XsdDateTimeKind.Date), true))
            .IsNotEqualTo(Key(Moment("2020-01-01T00:00:00Z", XsdDateTimeKind.DateTime), true));
}
