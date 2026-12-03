namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Integers;

using System.Threading.Tasks;

/// <summary>Word numbering in Dutch (<c>nl</c>): cardinals and ordinals.</summary>
public class FormatIntegerDutchTests
{
    private const string Lang = "nl";

    [Test]
    [Arguments("0", "nul")]
    [Arguments("1", "een")]
    [Arguments("2", "twee")]
    [Arguments("12", "twaalf")]
    [Arguments("13", "dertien")]
    [Arguments("19", "negentien")]
    [Arguments("20", "twintig")]
    [Arguments("21", "eenentwintig")]
    [Arguments("22", "tweeëntwintig")]
    [Arguments("23", "drieëntwintig")]
    [Arguments("24", "vierentwintig")]
    [Arguments("99", "negenennegentig")]
    [Arguments("100", "honderd")]
    [Arguments("101", "honderdeen")]
    [Arguments("123", "honderddrieëntwintig")]
    [Arguments("200", "tweehonderd")]
    [Arguments("1000", "duizend")]
    [Arguments("1001", "duizendeen")]
    [Arguments("2000", "tweeduizend")]
    [Arguments("2024", "tweeduizendvierentwintig")]
    [Arguments("21000", "eenentwintigduizend")]
    [Arguments("100000", "honderdduizend")]
    [Arguments("1000000", "een miljoen")]
    [Arguments("2000000", "twee miljoen")]
    [Arguments("1000000000", "een miljard")]
    [Arguments("1234567", "een miljoen tweehonderdvierendertigduizendvijfhonderdzevenenzestig")]
    [Arguments(
        "999999999999",
        "negenhonderdnegenennegentig miljard negenhonderdnegenennegentig miljoen negenhonderdnegenennegentigduizendnegenhonderdnegenennegentig"
    )]
    public async Task Cardinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("0", "nulde")]
    [Arguments("1", "eerste")]
    [Arguments("2", "tweede")]
    [Arguments("3", "derde")]
    [Arguments("4", "vierde")]
    [Arguments("8", "achtste")]
    [Arguments("12", "twaalfde")]
    [Arguments("13", "dertiende")]
    [Arguments("19", "negentiende")]
    [Arguments("20", "twintigste")]
    [Arguments("21", "eenentwintigste")]
    [Arguments("30", "dertigste")]
    [Arguments("100", "honderdste")]
    [Arguments("101", "honderdeerste")]
    [Arguments("103", "honderdderde")]
    [Arguments("1000", "duizendste")]
    [Arguments("1000000", "een miljoenste")]
    public async Task Ordinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w;o", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("22", "W", "TWEEËNTWINTIG")]
    [Arguments("123", "Ww", "Honderddrieëntwintig")]
    [Arguments("-21", "w", "-eenentwintig")]
    [Arguments("1", "1;o", "1e")]
    [Arguments("25", "1;o", "25e")]
    [Arguments("1000000000000", "w", "1000000000000")]
    [Arguments("5", "1", "5")]
    public async Task Modifiers_Negative_AndDecimalOrdinals(string value, string picture, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, picture, Lang)).IsEqualTo(expected);
}
