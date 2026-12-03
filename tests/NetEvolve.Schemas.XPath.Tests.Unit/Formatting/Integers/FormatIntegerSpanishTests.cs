namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Integers;

using System.Threading.Tasks;

/// <summary>Word numbering in Spanish (<c>es</c>): cardinals and ordinals.</summary>
public class FormatIntegerSpanishTests
{
    private const string Lang = "es";

    [Test]
    [Arguments("0", "cero")]
    [Arguments("1", "uno")]
    [Arguments("2", "dos")]
    [Arguments("16", "dieciséis")]
    [Arguments("21", "veintiuno")]
    [Arguments("22", "veintidós")]
    [Arguments("23", "veintitrés")]
    [Arguments("30", "treinta")]
    [Arguments("31", "treinta y uno")]
    [Arguments("99", "noventa y nueve")]
    [Arguments("100", "cien")]
    [Arguments("101", "ciento uno")]
    [Arguments("200", "doscientos")]
    [Arguments("500", "quinientos")]
    [Arguments("999", "novecientos noventa y nueve")]
    [Arguments("1000", "mil")]
    [Arguments("1001", "mil uno")]
    [Arguments("2000", "dos mil")]
    [Arguments("21000", "veintiún mil")]
    [Arguments("31000", "treinta y un mil")]
    [Arguments("100000", "cien mil")]
    [Arguments("101000", "ciento un mil")]
    [Arguments("1000000", "un millón")]
    [Arguments("2000000", "dos millones")]
    [Arguments("21000000", "veintiún millones")]
    [Arguments("1000000000", "mil millones")]
    [Arguments("2000000000", "dos mil millones")]
    [Arguments("1234567", "un millón doscientos treinta y cuatro mil quinientos sesenta y siete")]
    [Arguments(
        "999999999999",
        "novecientos noventa y nueve mil novecientos noventa y nueve millones novecientos noventa y nueve mil novecientos noventa y nueve"
    )]
    public async Task Cardinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("0", "cero")]
    [Arguments("1", "primero")]
    [Arguments("2", "segundo")]
    [Arguments("3", "tercero")]
    [Arguments("4", "cuarto")]
    [Arguments("5", "quinto")]
    [Arguments("6", "sexto")]
    [Arguments("7", "séptimo")]
    [Arguments("8", "octavo")]
    [Arguments("9", "noveno")]
    [Arguments("10", "décimo")]
    [Arguments("11", "undécimo")]
    [Arguments("12", "duodécimo")]
    [Arguments("13", "décimo tercero")]
    [Arguments("20", "vigésimo")]
    [Arguments("21", "vigésimo primero")]
    [Arguments("22", "vigésimo segundo")]
    [Arguments("30", "trigésimo")]
    [Arguments("99", "nonagésimo noveno")]
    [Arguments("100", "centésimo")]
    [Arguments("101", "centésimo primero")]
    [Arguments("123", "centésimo vigésimo tercero")]
    [Arguments("200", "ducentésimo")]
    [Arguments("1000", "milésimo")]
    [Arguments("1001", "milésimo primero")]
    [Arguments("2000", "dosmilésimo")]
    [Arguments("21000", "veintiunmilésimo")]
    [Arguments("1000000", "millonésimo")]
    [Arguments("2000000", "dosmillonésimo")]
    public async Task Ordinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w;o", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("2", "W", "DOS")]
    [Arguments("16", "W", "DIECISÉIS")]
    [Arguments("123", "Ww", "Ciento Veintitrés")]
    [Arguments("-31", "w", "-treinta y uno")]
    [Arguments("1", "1;o", "1.º")]
    [Arguments("25", "1;o", "25.º")]
    [Arguments("1000000000000", "w", "1000000000000")]
    [Arguments("5", "1", "5")]
    public async Task Modifiers_Negative_AndDecimalOrdinals(string value, string picture, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, picture, Lang)).IsEqualTo(expected);
}
