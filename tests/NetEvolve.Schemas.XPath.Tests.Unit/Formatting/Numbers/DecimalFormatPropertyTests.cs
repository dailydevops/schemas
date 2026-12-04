namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Numbers;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// The properties of a non-default decimal format (Functions and Operators 3.1, 4.7.2 and 4.7.5), which the QT3 cases between the
/// default-format ranges exercise: separators, digit family, sign and symbol properties, and the special values.
/// </summary>
public class DecimalFormatPropertyTests
{
    private static string Format(string value, string picture, XPathDecimalFormat format) =>
        FormatNumberHarness.Xpath31(value, picture, "f", new FormatNumberHarness.Formats().Add("f", format));

    [Test]
    [Arguments("decimal:1234.5", "#.###,0", "1.234,5")]
    [Arguments("decimal:1234567.891", "#.##0,00", "1.234.567,89")]
    [Arguments("decimal:0.5", "0,0", "0,5")]
    public async Task SwappedSeparators_AreReadAndWritten(string value, string picture, string expected) =>
        await Assert
            .That(Format(value, picture, new XPathDecimalFormat { DecimalSeparator = ",", GroupingSeparator = "." }))
            .IsEqualTo(expected);

    [Test]
    [Arguments("decimal:1234.5", "0 000.0", "1 234.5")]
    [Arguments("integer:-5", "00", "-05")]
    public async Task OtherGroupingSeparator_IsWrittenAndRead(string value, string picture, string expected) =>
        await Assert
            .That(Format(value, picture, new XPathDecimalFormat { GroupingSeparator = " " }))
            .IsEqualTo(expected);

    [Test]
    [Arguments("double:NaN", "#", "not a number")]
    [Arguments("double:INF", "#", "∞")]
    [Arguments("double:-INF", "#", "~∞")]
    [Arguments("double:INF", "x#y;a#b", "x∞y")]
    [Arguments("double:-INF", "x#y;a#b", "a∞b")]
    [Arguments("double:INF", "#%", "∞%")]
    public async Task SpecialValues_UseTheFormatProperties(string value, string picture, string expected) =>
        await Assert
            .That(
                Format(
                    value,
                    picture,
                    new XPathDecimalFormat
                    {
                        NaN = "not a number",
                        Infinity = "∞",
                        MinusSign = "~",
                    }
                )
            )
            .IsEqualTo(expected);

    [Test]
    [Arguments("decimal:0.25", "0P", "25P")]
    [Arguments("decimal:0.025", "0M", "25M")]
    [Arguments("decimal:0.25", "0%", "0%")]
    [Arguments("decimal:0.25", "0‰", "0‰")]
    [Arguments("decimal:-0.25", "0P", "-25P")]
    public async Task PercentAndPerMille_OfAnotherFormat_AreThePropertySigns(
        string value,
        string picture,
        string expected
    ) =>
        await Assert
            .That(Format(value, picture, new XPathDecimalFormat { Percent = "P", PerMille = "M" }))
            .IsEqualTo(expected);

    [Test]
    [Arguments("integer:1234", "X٬XX٠", "١٬٢٣٤")]
    [Arguments("decimal:12.5", "٠٠٫٠", "١٢٫٥")]
    [Arguments("integer:7", "٠٠٠", "٠٠٧")]
    public async Task ArabicDigitFamily_IsReadAndWritten(string value, string picture, string expected) =>
        await Assert
            .That(
                Format(
                    value,
                    picture,
                    new XPathDecimalFormat
                    {
                        ZeroDigit = "٠",
                        GroupingSeparator = "٬",
                        DecimalSeparator = "٫",
                        Digit = "X",
                    }
                )
            )
            .IsEqualTo(expected);

    [Test]
    [Arguments("integer:-1234", "#,##0|(#,##0)", "(1,234)")]
    [Arguments("integer:1234", "#,##0|(#,##0)", "1,234")]
    [Arguments("integer:-1234", "#,##0", "−1,234")]
    public async Task PatternSeparatorAndMinusSign_AreProperties(string value, string picture, string expected) =>
        await Assert
            .That(Format(value, picture, new XPathDecimalFormat { PatternSeparator = "|", MinusSign = "−" }))
            .IsEqualTo(expected);

    [Test]
    [Arguments("decimal:12345.678", "00.000E0", "12.346E3")]
    public async Task ExponentSeparatorProperty_StartsTheExponent(string value, string picture, string expected) =>
        await Assert
            .That(Format(value, picture, new XPathDecimalFormat { ExponentSeparator = "E" }))
            .IsEqualTo(expected);

    [Test]
    [Arguments("decimal:12.5", "@@0.0", "12.5")]
    [Arguments("decimal:12.5", "@0.00", "12.50")]
    public async Task OptionalDigitProperty_IsTheDigitSign(string value, string picture, string expected) =>
        await Assert.That(Format(value, picture, new XPathDecimalFormat { Digit = "@" })).IsEqualTo(expected);

    // A character that is no property of the format is passive, and a passive character between two active ones is FODF1310 (4.7.3).
    [Test]
    [Arguments("#,##0;(#,##0)")]
    [Arguments("00.000")]
    public async Task CharacterOfAnotherFormat_BetweenActiveCharacters_IsFODF1310(string picture) =>
        await Assert
            .That(
                Format(
                    "decimal:12345.678",
                    picture,
                    new XPathDecimalFormat
                    {
                        PatternSeparator = "|",
                        DecimalSeparator = ",",
                        GroupingSeparator = " ",
                    }
                )
            )
            .IsEqualTo("error:FODF1310");

    [Test]
    public async Task OtherExponentSeparator_MakesLowerCaseEPassive() =>
        await Assert
            .That(Format("decimal:12345.678", "00.000e0", new XPathDecimalFormat { ExponentSeparator = "E" }))
            .IsEqualTo("error:FODF1310");
}
