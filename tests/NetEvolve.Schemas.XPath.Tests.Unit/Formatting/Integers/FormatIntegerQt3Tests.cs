namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Integers;

using System.Threading.Tasks;

/// <summary>The ordinal variation, the enumerated sequences, and the Japanese numerals of <c>format-integer</c> (QT3 cases).</summary>
public class FormatIntegerQt3Tests
{
    [Test]
    [Arguments("1", "Ww;o(-er)", "de", "Erster")]
    [Arguments("1", "Ww;o(-e)", "de", "Erste")]
    [Arguments("5", "Ww;o(-o)", "it", "Quinto")]
    [Arguments("5", "Ww;o(-a)", "it", "Quinta")]
    [Arguments("5", "Ww;o(%spellout-ordinal-masculine)", "it", "Quinto")]
    [Arguments("5", "Ww;o(%spellout-ordinal-feminine)", "it", "Quinta")]
    [Arguments("5", "w;o(-a)", "en", "fifth")]
    [Arguments("5", "w;o(-a)", null, "fifth")]
    [Arguments("5", "w;o(%x)", "it", "quinto")]
    public async Task Ordinal_WithAVariation_AdaptsTheEnding(
        string value,
        string picture,
        string? language,
        string expected
    ) => await Assert.That(FormatIntegerHarness.Format(value, picture, language)).IsEqualTo(expected);

    [Test]
    [Arguments("①", "1", "①")]
    [Arguments("①", "20", "⑳")]
    [Arguments("①", "21", "21")]
    [Arguments("⑴", "5", "⑸")]
    [Arguments("⒈", "5", "⒌")]
    public async Task EnumeratedSequence_CountsToTwenty_ThenFallsBackToDecimal(
        string picture,
        string value,
        string expected
    ) => await Assert.That(FormatIntegerHarness.Format(value, picture)).IsEqualTo(expected);

    [Test]
    [Arguments("0", "〇")]
    [Arguments("9", "九")]
    [Arguments("10", "十")]
    [Arguments("11", "十一")]
    [Arguments("20", "二十")]
    [Arguments("151", "百五十一")]
    [Arguments("302", "三百二")]
    [Arguments("2025", "二千二十五")]
    [Arguments("1000", "千")]
    [Arguments("10000", "10000")]
    public async Task KanjiSequence_WritesJapaneseNumerals(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "一")).IsEqualTo(expected);
}
