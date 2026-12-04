namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Numbers;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Formatting.Numbers;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The decimal format model with all its properties, the exponent separator that the 3.1 rules add, the validation that a host reaches
/// before a call, and the function built over its own namespace context.
/// </summary>
public class DecimalFormatModelTests
{
    [Test]
    public async Task DefaultFormat_HasTheSpecificationDefaults()
    {
        var format = DecimalFormatModel.Default;

        await Assert.That(format.DecimalSeparator).IsEqualTo('.');
        await Assert.That(format.GroupingSeparator).IsEqualTo(',');
        await Assert.That(format.ExponentSeparator).IsEqualTo('e');
        await Assert.That(format.MinusSign).IsEqualTo('-');
        await Assert.That(format.Percent).IsEqualTo('%');
        await Assert.That(format.PerMille).IsEqualTo('‰');
        await Assert.That(format.ZeroDigit).IsEqualTo('0');
        await Assert.That(format.Digit).IsEqualTo('#');
        await Assert.That(format.PatternSeparator).IsEqualTo(';');
        await Assert.That(format.Infinity).IsEqualTo("Infinity");
        await Assert.That(format.NaN).IsEqualTo("NaN");
    }

    [Test]
    public async Task TryCreate_SnapshotsEveryProperty_SoALaterChangeDoesNotReachTheModel()
    {
        var source = new XPathDecimalFormat
        {
            DecimalSeparator = ",",
            GroupingSeparator = ".",
            ExponentSeparator = "E",
            MinusSign = "~",
            Percent = "p",
            PerMille = "m",
            ZeroDigit = "٠",
            Digit = "d",
            PatternSeparator = "|",
            Infinity = "inf",
            NaN = "nan",
        };

        var created = DecimalFormatModel.TryCreate(source, NumberPictureRules.Xpath31, out var model, out var problem);
        source.DecimalSeparator = ";";

        await Assert.That(created).IsTrue();
        await Assert.That(problem).IsNull();
        await Assert.That(model!.DecimalSeparator).IsEqualTo(',');
        await Assert.That(model.GroupingSeparator).IsEqualTo('.');
        await Assert.That(model.ExponentSeparator).IsEqualTo('E');
        await Assert.That(model.MinusSign).IsEqualTo('~');
        await Assert.That(model.Percent).IsEqualTo('p');
        await Assert.That(model.PerMille).IsEqualTo('m');
        await Assert.That(model.ZeroDigit).IsEqualTo('٠');
        await Assert.That(model.Digit).IsEqualTo('d');
        await Assert.That(model.PatternSeparator).IsEqualTo('|');
        await Assert.That(model.Infinity).IsEqualTo("inf");
        await Assert.That(model.NaN).IsEqualTo("nan");
    }

    [Test]
    public async Task XPathDecimalFormat_ExponentSeparator_DefaultsToTheLowercaseLetterE() =>
        await Assert.That(new XPathDecimalFormat().ExponentSeparator).IsEqualTo("e");

    // The characters a picture reads must differ: the 3.1 rules add the exponent separator and every digit of the family.
    [Test]
    public async Task TryCreate_ExponentSeparatorThatClashes_IsInvalidUnder31AndValidUnderXslt20()
    {
        var format = new XPathDecimalFormat { ExponentSeparator = "#" };

        var xpath31 = DecimalFormatModel.TryCreate(format, NumberPictureRules.Xpath31, out _, out var problem31);
        var xslt20 = DecimalFormatModel.TryCreate(format, NumberPictureRules.Xslt20, out var model, out _);

        await Assert.That(xpath31).IsFalse();
        await Assert.That(problem31).IsNotNull();
        await Assert.That(xslt20).IsTrue();
        await Assert.That(model).IsNotNull();
    }

    [Test]
    public async Task TryCreate_AnotherDigitOfTheFamilyAsASeparator_IsInvalidUnder31AndValidUnderXslt20()
    {
        var format = new XPathDecimalFormat { DecimalSeparator = "5" };

        await Assert.That(DecimalFormatModel.TryCreate(format, NumberPictureRules.Xpath31, out _, out _)).IsFalse();
        await Assert.That(DecimalFormatModel.TryCreate(format, NumberPictureRules.Xslt20, out _, out _)).IsTrue();
    }

    [Test]
    public async Task TryCreate_NullStrings_AreInvalid()
    {
        await Assert
            .That(
                DecimalFormatModel.TryCreate(
                    new XPathDecimalFormat { Infinity = null! },
                    NumberPictureRules.Xpath31,
                    out _,
                    out _
                )
            )
            .IsFalse();
        await Assert
            .That(
                DecimalFormatModel.TryCreate(
                    new XPathDecimalFormat { NaN = null! },
                    NumberPictureRules.Xslt20,
                    out _,
                    out _
                )
            )
            .IsFalse();
    }

    [Test]
    public async Task UnknownFormatError_NullName_ThrowsArgumentNullException() =>
        await Assert.That(() => FormatNumberErrors.UnknownFormat(false, null!)).Throws<ArgumentNullException>();

    [Test]
    public async Task TryCreate_NullFormat_ThrowsArgumentNullException() =>
        await Assert
            .That(() => DecimalFormatModel.TryCreate(null!, NumberPictureRules.Xpath31, out _, out _))
            .Throws<ArgumentNullException>();

    // The examples of Functions and Operators 3.1 (4.7.2) with the exponent separator E of the decimal format fortran.
    [Test]
    [Arguments("decimal:1234.5678", "00.000E0", "12.346E2")]
    [Arguments("decimal:0.234", "0.0E0", "2.3E-1")]
    [Arguments("decimal:0.234", "#.00E0", "0.23E0")]
    [Arguments("decimal:0.234", ".00E0", ".23E0")]
    [Arguments("integer:-1234", "0.0E0", "-1.2E3")]
    public async Task Exponent_WithTheExponentSeparatorOfTheFormat_UsesThatCharacter(
        string value,
        string picture,
        string expected
    )
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "fortran",
            new XPathDecimalFormat { ExponentSeparator = "E" }
        );

        await Assert.That(FormatNumberHarness.Xpath31(value, picture, "fortran", formats)).IsEqualTo(expected);
    }

    // The default exponent separator is the lowercase e, so the capital letter is a passive character of a picture for the default format.
    [Test]
    public async Task Exponent_CapitalLetterWithTheDefaultFormat_IsPassive() =>
        await Assert.That(FormatNumberHarness.Xpath31("decimal:1.5", "0.0E0")).IsEqualTo("error:FODF1310");

    // The exponent separator is read under the 3.1 rules only: a clash with another character is no error under XSLT 2.0.
    [Test]
    public async Task Exponent_PropertyThatClashesWithTheDigitSign_IsIgnoredUnderXslt20()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "clash",
            new XPathDecimalFormat { ExponentSeparator = "#" }
        );

        await Assert.That(FormatNumberHarness.Xslt20("integer:5", "#0", "clash", formats)).IsEqualTo("5");
        await Assert.That(FormatNumberHarness.Xpath31("integer:5", "#0", "clash", formats)).IsEqualTo("error:FODF1310");
    }

    // A picture whose mantissa has no decimal separator and no mandatory digit gets the adjusted fraction size, and the separator is written (limitation).
    [Test]
    public async Task Exponent_PictureWithoutADecimalSeparator_GetsTheAdjustedFractionSize() =>
        await Assert.That(FormatNumberHarness.Xpath31("decimal:0.123", "#e0")).IsEqualTo("0.1e0");

    // Every property holds one code point as a string, so a character beyond the Basic Multilingual Plane is possible (#1940).
    [Test]
    public async Task ZeroDigit_BeyondTheBasicMultilingualPlane_FormatsTheDigitsAsSurrogatePairs()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "bold",
            new XPathDecimalFormat { ZeroDigit = "\U0001D7CE" }
        );

        var result = FormatNumberHarness.Xpath31("decimal:1203.45", "\U0001D7CE.\U0001D7CE\U0001D7CE", "bold", formats);

        await Assert.That(result).IsEqualTo("\U0001D7CF\U0001D7D0\U0001D7CE\U0001D7D1.\U0001D7D2\U0001D7D3");
    }

    [Test]
    public async Task ZeroDigit_BeyondTheBasicMultilingualPlane_IsAnyDigitOfTheFamilyUnderTheXpath31Rules()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "bold",
            new XPathDecimalFormat { ZeroDigit = "\U0001D7CE" }
        );

        // The picture uses the digit one of the family; the 3.1 rules read it as a mandatory digit.
        await Assert
            .That(FormatNumberHarness.Xpath31("integer:7", "\U0001D7D5\U0001D7D5", "bold", formats))
            .IsEqualTo("\U0001D7CE\U0001D7D5");
    }

    [Test]
    public async Task Exponent_WithSupplementaryCharacters_WritesTheSeparatorSignAndDigits()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "wide",
            new XPathDecimalFormat
            {
                ZeroDigit = "\U0001D7CE",
                ExponentSeparator = "\U0001D41E",
                MinusSign = "\U0001D7F0",
                DecimalSeparator = "\U0001D7F1",
                GroupingSeparator = "\U0001D7F2",
            }
        );

        var result = FormatNumberHarness.Xpath31(
            "decimal:0.00012345",
            "\U0001D7CE\U0001D7F1\U0001D7CE\U0001D7CE\U0001D41E\U0001D7CE",
            "wide",
            formats
        );

        await Assert.That(result).IsEqualTo("\U0001D7CF\U0001D7F1\U0001D7D0\U0001D7D1\U0001D41E\U0001D7F0\U0001D7D2");
    }

    [Test]
    public async Task Grouping_WithSupplementaryCharacters_InsertsTheSeparator()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "wide",
            new XPathDecimalFormat { GroupingSeparator = "\U0001D7F2", DecimalSeparator = "\U0001D7F1" }
        );

        var result = FormatNumberHarness.Xpath31("decimal:1234567.5", "#\U0001D7F2###\U0001D7F10", "wide", formats);

        await Assert.That(result).IsEqualTo("1\U0001D7F2234\U0001D7F2567\U0001D7F15");
    }

    [Test]
    public async Task PatternSeparatorAndMinusSign_WithSupplementaryCharacters_SelectTheNegativeSubPicture()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "wide",
            new XPathDecimalFormat { PatternSeparator = "\U0001D7F3", MinusSign = "\U0001D7F0" }
        );

        await Assert
            .That(FormatNumberHarness.Xpath31("integer:-5", "0\U0001D7F3(0)", "wide", formats))
            .IsEqualTo("(5)");
        await Assert.That(FormatNumberHarness.Xpath31("integer:-5", "0", "wide", formats)).IsEqualTo("\U0001D7F05");
        await Assert
            .That(FormatNumberHarness.Xpath31("integer:5", "0\U0001D7F30\U0001D7F30", "wide", formats))
            .IsEqualTo("error:FODF1310");
    }

    [Test]
    public async Task PercentAndPerMille_WithSupplementaryCharacters_ScaleTheNumber()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "wide",
            new XPathDecimalFormat
            {
                Percent = "\U0001F4AF",
                PerMille = "\U0001D7F4",
                Digit = "\U0001D7F5",
            }
        );

        await Assert
            .That(FormatNumberHarness.Xpath31("decimal:0.25", "\U0001F4AF\U0001D7F5\U0001D7F50", "wide", formats))
            .IsEqualTo("\U0001F4AF25");
        await Assert
            .That(FormatNumberHarness.Xpath31("decimal:0.25", "0\U0001D7F4", "wide", formats))
            .IsEqualTo("250\U0001D7F4");
        await Assert
            .That(FormatNumberHarness.Xpath31("decimal:0.25", "0\U0001F4AF\U0001D7F4", "wide", formats))
            .IsEqualTo("error:FODF1310");
    }

    [Test]
    public async Task Picture_WithALoneSurrogateAmongPassiveCharacters_KeepsItInThePrefix()
    {
        var picture = "\uD800" + "0";

        await Assert.That(FormatNumberHarness.Xpath31("integer:5", picture)).IsEqualTo("\uD8005");
    }

    [Test]
    public async Task Picture_WithALoneHighSurrogateAtTheEnd_KeepsItInTheSuffix()
    {
        var formats = new FormatNumberHarness.Formats().Add("wide", new XPathDecimalFormat { Percent = "\U0001F4AF" });

        await Assert.That(FormatNumberHarness.Xpath31("integer:5", "0\uD83D", "wide", formats)).IsEqualTo("5\uD83D");
    }

    [Test]
    public async Task Picture_LongerThanTheStackLimit_IsReadByCodePoint()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "bold",
            new XPathDecimalFormat { ZeroDigit = "\U0001D7CE" }
        );
        var prefix = new string('x', 300);

        await Assert
            .That(FormatNumberHarness.Xpath31("integer:5", prefix + "\U0001D7CE", "bold", formats))
            .IsEqualTo(prefix + "\U0001D7D3");
    }

    [Test]
    public async Task Picture_WithAHighSurrogateThatDoesNotMatchTheFormat_StaysPassive()
    {
        var formats = new FormatNumberHarness.Formats().Add("wide", new XPathDecimalFormat { Percent = "\U0001F4AF" });

        // U+1F4AE shares the high surrogate with the percent sign but is another character.
        await Assert
            .That(FormatNumberHarness.Xpath31("decimal:0.25", "\U0001F4AE0", "wide", formats))
            .IsEqualTo("\U0001F4AE0");
    }

    // The property is exactly one code point: empty, several code points, and a lone surrogate are invalid for each of the nine properties.
    [Test]
    [Arguments("DecimalSeparator", "", "decimal-separator")]
    [Arguments("GroupingSeparator", "ab", "grouping-separator")]
    [Arguments("ExponentSeparator", "\uD800", "exponent-separator")]
    [Arguments("MinusSign", "\uDC00", "minus-sign")]
    [Arguments("Percent", "\U0001D7CE\U0001D7CE", "percent")]
    [Arguments("PerMille", "\uDC00\uD800", "per-mille")]
    [Arguments("ZeroDigit", "\U0001D7CE0", "zero-digit")]
    [Arguments("Digit", "", "digit")]
    [Arguments("PatternSeparator", "\uD800x", "pattern-separator")]
    public async Task TryCreate_PropertyThatIsNotExactlyOneCodePoint_IsInvalid(
        string property,
        string value,
        string name
    )
    {
        var format = new XPathDecimalFormat();
        typeof(XPathDecimalFormat).GetProperty(property)!.SetValue(format, value);

        var created = DecimalFormatModel.TryCreate(format, NumberPictureRules.Xpath31, out var model, out var problem);

        await Assert.That(created).IsFalse();
        await Assert.That(model).IsNull();
        await Assert.That(problem).Contains(name).And.Contains("exactly one Unicode code point");
    }

    [Test]
    public async Task TryCreate_PropertyThatIsNull_IsInvalid()
    {
        var format = new XPathDecimalFormat { Digit = null! };

        await Assert.That(DecimalFormatModel.TryCreate(format, NumberPictureRules.Xslt20, out _, out _)).IsFalse();
    }

    [Test]
    public async Task TryCreate_InvalidProperty_FailsTheFormatNumberCallWithTheDecimalFormatError()
    {
        var formats = new FormatNumberHarness.Formats().Add("bad", new XPathDecimalFormat { ZeroDigit = "\uD835" });

        await Assert.That(FormatNumberHarness.Xpath31("integer:5", "0", "bad", formats)).IsEqualTo("error:FODF1310");
    }

    [Test]
    public async Task TryCreate_SupplementaryCharacters_AreSnapshottedAsCodePoints()
    {
        var source = new XPathDecimalFormat
        {
            ZeroDigit = "\U0001D7CE",
            MinusSign = "\U0001D7F0",
            PatternSeparator = "\U0001D7F3",
        };

        var created = DecimalFormatModel.TryCreate(source, NumberPictureRules.Xpath31, out var model, out _);

        await Assert.That(created).IsTrue();
        await Assert.That(model!.ZeroDigit).IsEqualTo(0x1D7CE);
        await Assert.That(model.MinusSign).IsEqualTo(0x1D7F0);
        await Assert.That(model.MinusSignText).IsEqualTo("\U0001D7F0");
        await Assert.That(model.PatternSeparator).IsEqualTo(0x1D7F3);
        await Assert.That(model.PatternSeparatorText).IsEqualTo("\U0001D7F3");
    }

    // A prefixed name is resolved by the namespace context the function was built with; the default catalog has none (#752).
    [Test]
    public async Task PrefixedName_WithANamespaceContext_IsResolved()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            new XPathQName("urn:x", "fmt"),
            new XPathDecimalFormat { GroupingSeparator = ".", DecimalSeparator = "," }
        );
        var namespaces = new Namespaces("p", "urn:x");
        using var context = new XPathEvaluationContext();
        context.Host.DecimalFormats = formats;
        XdmSequence[] arguments =
        [
            XdmSequence.Create(XdmItem.FromDecimal(XsdDecimal.Parse("1234.5").Value)),
            XdmSequence.Create(XdmItem.FromString("#.##0,0")),
            XdmSequence.Create(XdmItem.FromString("p:fmt")),
        ];

        var xpath3 = FormatNumberHarness.Call(FormatNumberFunction.ForXPath3(namespaces), context, arguments);
        var xslt20 = FormatNumberHarness.Call(FormatNumberFunction.ForXslt20(namespaces), context, arguments);
        var unbound = FormatNumberHarness.Call(FormatNumberFunction.ForXPath3(), context, arguments);

        await Assert.That(xpath3).IsEqualTo("1.234,5");
        await Assert.That(xslt20).IsEqualTo("1.234,5");
        await Assert.That(unbound).IsEqualTo("error:FODF1280");
    }

    private sealed class Namespaces(string prefix, string namespaceName) : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> candidate, out string? resolved)
        {
            var found = candidate.SequenceEqual(prefix.AsSpan());
            resolved = found ? namespaceName : null;
            return found;
        }
    }
}
