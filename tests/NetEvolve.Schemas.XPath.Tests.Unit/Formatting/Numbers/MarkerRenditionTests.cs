namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Numbers;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The decimal format properties of XSLT 4.0 (qtspecs issue 1048) under XPath 4.0: a separator, percent, or per-mille property is one
/// character or <c>m:r</c>, the one-character marker that the picture string uses and the rendition that the result shows; the minus
/// sign is any string. The XPath 3.1 rules read none of it.
/// </summary>
public class MarkerRenditionTests
{
    private static string V40(string value, string picture, XPathDecimalFormat format) =>
        FormatNumberHarness.Run(
            XPathVersion.V40,
            XPathHostRequirements.None,
            value,
            picture,
            null,
            new FormatNumberHarness.Formats().Add(string.Empty, format)
        );

    private static string V31(string value, string picture, XPathDecimalFormat format) =>
        FormatNumberHarness.Xpath31(value, picture, null, new FormatNumberHarness.Formats().Add(string.Empty, format));

    [Test]
    public async Task DecimalSeparator_Rendition_IsWrittenInTheResult() =>
        await Assert
            .That(V40("decimal:1.5", "0D00", new XPathDecimalFormat { DecimalSeparator = "D:dot" }))
            .IsEqualTo("1dot50");

    [Test]
    public async Task GroupingSeparator_Rendition_IsWrittenInTheIntegerAndFractionParts() =>
        await Assert
            .That(V40("decimal:1234567.1234", "#G##0.0G000", new XPathDecimalFormat { GroupingSeparator = "G:--" }))
            .IsEqualTo("1--234--567.1--234");

    [Test]
    public async Task ExponentSeparator_Rendition_IsWrittenBeforeTheExponent() =>
        await Assert
            .That(V40("double:1234", "0.0X0", new XPathDecimalFormat { ExponentSeparator = "X:^^" }))
            .IsEqualTo("1.2^^3");

    [Test]
    public async Task Percent_Rendition_ReplacesTheMarkerInPrefixAndSuffix()
    {
        var format = new XPathDecimalFormat { Percent = "P:pct" };

        await Assert.That(V40("decimal:0.5", "0P", format)).IsEqualTo("50pct");
        await Assert.That(V40("decimal:0.5", "P0", format)).IsEqualTo("pct50");
    }

    [Test]
    public async Task PerMille_Rendition_ReplacesTheMarker() =>
        await Assert.That(V40("decimal:0.5", "0M", new XPathDecimalFormat { PerMille = "M:pm" })).IsEqualTo("500pm");

    [Test]
    public async Task Rendition_MayBeEmpty() =>
        await Assert
            .That(V40("decimal:1.5", "0D0", new XPathDecimalFormat { DecimalSeparator = "D:" }))
            .IsEqualTo("15");

    [Test]
    public async Task Marker_MayBeASurrogatePair() =>
        await Assert
            .That(V40("decimal:1.5", "0\U0001D7D8" + "0", new XPathDecimalFormat { DecimalSeparator = "\U0001D7D8:x" }))
            .IsEqualTo("1x5");

    [Test]
    public async Task MinusSign_AnyString_PrefixesANegativeNumber() =>
        await Assert.That(V40("integer:-5", "0", new XPathDecimalFormat { MinusSign = "MINUS " })).IsEqualTo("MINUS 5");

    [Test]
    public async Task MinusSign_AnyString_SignsANegativeExponent() =>
        await Assert
            .That(V40("double:0.00012", "0.0e0", new XPathDecimalFormat { MinusSign = "MINUS" }))
            .IsEqualTo("1.2eMINUS4");

    [Test]
    public async Task Percent_Rendition_AppearsInTheInfinityResult() =>
        await Assert
            .That(V40("double:INF", "0P", new XPathDecimalFormat { Percent = "P:pct", Infinity = "INF" }))
            .IsEqualTo("INFpct");

    // The marker, not the rendition, takes part in the distinct values rule.
    [Test]
    public async Task EqualMarkers_WithDifferentRenditions_AreNotDistinct() =>
        await Assert
            .That(V40("integer:5", "0", new XPathDecimalFormat { DecimalSeparator = "x:a", GroupingSeparator = "x:b" }))
            .IsEqualTo("error:FODF1310");

    // One schema can hold two formats with one marker and one picture but different renditions.
    [Test]
    public async Task SamePicture_InTwoFormats_UsesEachRendition()
    {
        var one = new XPathDecimalFormat { DecimalSeparator = "D:one" };
        var two = new XPathDecimalFormat { DecimalSeparator = "D:two" };

        await Assert.That(V40("decimal:1.5", "0D0", one)).IsEqualTo("1one5");
        await Assert.That(V40("decimal:1.5", "0D0", two)).IsEqualTo("1two5");
    }

    [Test]
    [Arguments("DecimalSeparator", "ab")]
    [Arguments("DecimalSeparator", "ab:c")]
    [Arguments("DecimalSeparator", "")]
    [Arguments("MinusSign", "")]
    [Arguments("ZeroDigit", "0:x")]
    [Arguments("Digit", "#:x")]
    [Arguments("PatternSeparator", ";:x")]
    public async Task InvalidForm_IsRefused(string property, string value)
    {
        var format = new XPathDecimalFormat();
        typeof(XPathDecimalFormat).GetProperty(property)!.SetValue(format, value);

        await Assert.That(V40("integer:5", "0", format)).IsEqualTo("error:FODF1310");
    }

    [Test]
    public async Task Xpath31Rules_ReadNeitherTheMarkerForm_NorALongMinusSign()
    {
        await Assert
            .That(V31("decimal:1.5", "0D0", new XPathDecimalFormat { DecimalSeparator = "D:dot" }))
            .IsEqualTo("error:FODF1310");
        await Assert
            .That(V31("integer:-5", "0", new XPathDecimalFormat { MinusSign = "MINUS" }))
            .IsEqualTo("error:FODF1310");
    }
}
