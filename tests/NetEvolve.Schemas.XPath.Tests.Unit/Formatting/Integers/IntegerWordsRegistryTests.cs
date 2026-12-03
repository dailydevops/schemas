namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Integers;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Formatting.Integers;

/// <summary>The language selection of the number words of <c>fn:format-integer</c>.</summary>
public class IntegerWordsRegistryTests
{
    [Test]
    [Arguments(null, "en")]
    [Arguments("", "en")]
    [Arguments("en", "en")]
    [Arguments("en-GB", "en")]
    [Arguments("de", "de")]
    [Arguments("DE-at", "de")]
    [Arguments("fr-CA", "fr")]
    [Arguments("es", "es")]
    [Arguments("it", "it")]
    [Arguments("NL", "nl")]
    [Arguments("ja", "en")]
    [Arguments("x-private", "en")]
    [Arguments("!!", "en")]
    public async Task Resolve_MatchesThePrimarySubtag(string? language, string expected) =>
        await Assert.That(IntegerWordsRegistry.Resolve(language).Language).IsEqualTo(expected);

    [Test]
    public async Task Languages_ListsEveryTable() =>
        await Assert.That(IntegerWordsRegistry.Languages()).IsEquivalentTo(["en", "de", "fr", "es", "it", "nl"]);

    [Test]
    [Arguments("de", "1000000000000", "w", "1000000000000")]
    [Arguments("fr", "1000000000000", "w;o", "1000000000000e")]
    [Arguments("fr", "1000000000001", "w;o", "1000000000001e")]
    [Arguments("en", "1000000000000", "w", "one trillion")]
    [Arguments("es", "-5", "1;o", "-5.º")]
    [Arguments("de", "5", "I;o", "V")]
    public async Task OutOfRange_IsWrittenInDigits(string language, string value, string picture, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, picture, language)).IsEqualTo(expected);
}
