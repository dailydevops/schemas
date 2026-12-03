namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Integers;

using System.Threading.Tasks;

/// <summary>Word numbering in French (<c>fr</c>): cardinals and ordinals.</summary>
public class FormatIntegerFrenchTests
{
    private const string Lang = "fr";

    [Test]
    [Arguments("0", "zéro")]
    [Arguments("1", "un")]
    [Arguments("11", "onze")]
    [Arguments("16", "seize")]
    [Arguments("17", "dix-sept")]
    [Arguments("20", "vingt")]
    [Arguments("21", "vingt et un")]
    [Arguments("22", "vingt-deux")]
    [Arguments("31", "trente et un")]
    [Arguments("61", "soixante et un")]
    [Arguments("70", "soixante-dix")]
    [Arguments("71", "soixante et onze")]
    [Arguments("77", "soixante-dix-sept")]
    [Arguments("80", "quatre-vingts")]
    [Arguments("81", "quatre-vingt-un")]
    [Arguments("91", "quatre-vingt-onze")]
    [Arguments("99", "quatre-vingt-dix-neuf")]
    [Arguments("100", "cent")]
    [Arguments("101", "cent un")]
    [Arguments("200", "deux cents")]
    [Arguments("201", "deux cent un")]
    [Arguments("280", "deux cent quatre-vingts")]
    [Arguments("1000", "mille")]
    [Arguments("1001", "mille un")]
    [Arguments("2000", "deux mille")]
    [Arguments("80000", "quatre-vingt mille")]
    [Arguments("200000", "deux cent mille")]
    [Arguments("1000000", "un million")]
    [Arguments("2000000", "deux millions")]
    [Arguments("80000000", "quatre-vingts millions")]
    [Arguments("200000000", "deux cents millions")]
    [Arguments("1000000000", "un milliard")]
    [Arguments("1234567", "un million deux cent trente-quatre mille cinq cent soixante-sept")]
    [Arguments(
        "999999999999",
        "neuf cent quatre-vingt-dix-neuf milliards neuf cent quatre-vingt-dix-neuf millions neuf cent quatre-vingt-dix-neuf mille neuf cent quatre-vingt-dix-neuf"
    )]
    public async Task Cardinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("0", "zéroième")]
    [Arguments("1", "premier")]
    [Arguments("2", "deuxième")]
    [Arguments("3", "troisième")]
    [Arguments("4", "quatrième")]
    [Arguments("5", "cinquième")]
    [Arguments("9", "neuvième")]
    [Arguments("11", "onzième")]
    [Arguments("16", "seizième")]
    [Arguments("17", "dix-septième")]
    [Arguments("21", "vingt et unième")]
    [Arguments("30", "trentième")]
    [Arguments("70", "soixante-dixième")]
    [Arguments("71", "soixante et onzième")]
    [Arguments("80", "quatre-vingtième")]
    [Arguments("100", "centième")]
    [Arguments("200", "deux centième")]
    [Arguments("1000", "millième")]
    [Arguments("1000000", "un millionième")]
    [Arguments("2000000", "deux millionième")]
    public async Task Ordinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w;o", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("22", "W", "VINGT-DEUX")]
    [Arguments("21", "Ww", "Vingt Et Un")]
    [Arguments("-80", "w", "-quatre-vingts")]
    [Arguments("1", "1;o", "1er")]
    [Arguments("2", "1;o", "2e")]
    [Arguments("21", "1;o", "21e")]
    [Arguments("1000000000000", "w", "1000000000000")]
    [Arguments("5", "1", "5")]
    public async Task Modifiers_Negative_AndDecimalOrdinals(string value, string picture, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, picture, Lang)).IsEqualTo(expected);
}
