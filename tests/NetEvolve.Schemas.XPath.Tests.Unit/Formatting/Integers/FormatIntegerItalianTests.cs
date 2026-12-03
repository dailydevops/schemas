namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Integers;

using System.Threading.Tasks;

/// <summary>Word numbering in Italian (<c>it</c>): cardinals and ordinals.</summary>
public class FormatIntegerItalianTests
{
    private const string Lang = "it";

    [Test]
    [Arguments("0", "zero")]
    [Arguments("1", "uno")]
    [Arguments("3", "tre")]
    [Arguments("11", "undici")]
    [Arguments("16", "sedici")]
    [Arguments("17", "diciassette")]
    [Arguments("20", "venti")]
    [Arguments("21", "ventuno")]
    [Arguments("23", "ventitré")]
    [Arguments("28", "ventotto")]
    [Arguments("30", "trenta")]
    [Arguments("31", "trentuno")]
    [Arguments("38", "trentotto")]
    [Arguments("99", "novantanove")]
    [Arguments("100", "cento")]
    [Arguments("101", "centouno")]
    [Arguments("108", "centootto")]
    [Arguments("123", "centoventitré")]
    [Arguments("180", "centottanta")]
    [Arguments("181", "centottantuno")]
    [Arguments("200", "duecento")]
    [Arguments("1000", "mille")]
    [Arguments("1001", "milleuno")]
    [Arguments("2000", "duemila")]
    [Arguments("21000", "ventunomila")]
    [Arguments("100000", "centomila")]
    [Arguments("1000000", "un milione")]
    [Arguments("2000000", "due milioni")]
    [Arguments("1000000000", "un miliardo")]
    [Arguments("2000000000", "due miliardi")]
    [Arguments("1234567", "un milione duecentotrentaquattromilacinquecentosessantasette")]
    [Arguments(
        "999999999999",
        "novecentonovantanove miliardi novecentonovantanove milioni novecentonovantanovemilanovecentonovantanove"
    )]
    public async Task Cardinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("0", "zeresimo")]
    [Arguments("1", "primo")]
    [Arguments("2", "secondo")]
    [Arguments("3", "terzo")]
    [Arguments("4", "quarto")]
    [Arguments("5", "quinto")]
    [Arguments("6", "sesto")]
    [Arguments("7", "settimo")]
    [Arguments("8", "ottavo")]
    [Arguments("9", "nono")]
    [Arguments("10", "decimo")]
    [Arguments("11", "undicesimo")]
    [Arguments("16", "sedicesimo")]
    [Arguments("20", "ventesimo")]
    [Arguments("21", "ventunesimo")]
    [Arguments("23", "ventitreesimo")]
    [Arguments("26", "ventiseiesimo")]
    [Arguments("100", "centesimo")]
    [Arguments("101", "centounesimo")]
    [Arguments("1000", "millesimo")]
    [Arguments("2000", "duemillesimo")]
    [Arguments("1000000", "milionesimo")]
    [Arguments("2000000", "duemilionesimo")]
    [Arguments("1000000000", "miliardesimo")]
    public async Task Ordinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w;o", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("23", "W", "VENTITRÉ")]
    [Arguments("123", "Ww", "Centoventitré")]
    [Arguments("-21", "w", "-ventuno")]
    [Arguments("1", "1;o", "1º")]
    [Arguments("25", "1;o", "25º")]
    [Arguments("1000000000000", "w", "1000000000000")]
    [Arguments("5", "1", "5")]
    public async Task Modifiers_Negative_AndDecimalOrdinals(string value, string picture, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, picture, Lang)).IsEqualTo(expected);
}
