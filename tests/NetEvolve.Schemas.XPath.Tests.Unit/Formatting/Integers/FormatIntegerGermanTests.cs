namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Integers;

using System.Threading.Tasks;

/// <summary>Word numbering in German (<c>de</c>): cardinals and ordinals.</summary>
public class FormatIntegerGermanTests
{
    private const string Lang = "de";

    [Test]
    [Arguments("0", "null")]
    [Arguments("1", "eins")]
    [Arguments("2", "zwei")]
    [Arguments("12", "zwölf")]
    [Arguments("13", "dreizehn")]
    [Arguments("16", "sechzehn")]
    [Arguments("17", "siebzehn")]
    [Arguments("21", "einundzwanzig")]
    [Arguments("30", "dreißig")]
    [Arguments("99", "neunundneunzig")]
    [Arguments("100", "einhundert")]
    [Arguments("101", "einhunderteins")]
    [Arguments("123", "einhundertdreiundzwanzig")]
    [Arguments("1000", "eintausend")]
    [Arguments("1001", "eintausendeins")]
    [Arguments("2024", "zweitausendvierundzwanzig")]
    [Arguments("21000", "einundzwanzigtausend")]
    [Arguments("100000", "einhunderttausend")]
    [Arguments("1000000", "eine million")]
    [Arguments("2000000", "zwei millionen")]
    [Arguments("1234567", "eine million zweihundertvierunddreißigtausendfünfhundertsiebenundsechzig")]
    [Arguments("1000000000", "eine milliarde")]
    [Arguments("2500000000", "zwei milliarden fünfhundert millionen")]
    [Arguments(
        "999999999999",
        "neunhundertneunundneunzig milliarden neunhundertneunundneunzig millionen neunhundertneunundneunzigtausendneunhundertneunundneunzig"
    )]
    public async Task Cardinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("0", "nullte")]
    [Arguments("1", "erste")]
    [Arguments("2", "zweite")]
    [Arguments("3", "dritte")]
    [Arguments("4", "vierte")]
    [Arguments("7", "siebte")]
    [Arguments("8", "achte")]
    [Arguments("12", "zwölfte")]
    [Arguments("19", "neunzehnte")]
    [Arguments("20", "zwanzigste")]
    [Arguments("21", "einundzwanzigste")]
    [Arguments("30", "dreißigste")]
    [Arguments("100", "einhundertste")]
    [Arguments("101", "einhunderterste")]
    [Arguments("103", "einhundertdritte")]
    [Arguments("1000", "eintausendste")]
    [Arguments("1000000", "einmillionste")]
    [Arguments("2000000", "zweimillionste")]
    [Arguments("2500000000", "zwei milliarden fünfhundertmillionste")]
    [Arguments("1234567", "eine million zweihundertvierunddreißigtausendfünfhundertsiebenundsechzigste")]
    public async Task Ordinal_Words(string value, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, "w;o", Lang)).IsEqualTo(expected);

    [Test]
    [Arguments("30", "W", "DREISSIG")]
    [Arguments("21", "W;o", "EINUNDZWANZIGSTE")]
    [Arguments("123", "Ww", "Einhundertdreiundzwanzig")]
    [Arguments("1234567", "Ww", "Eine Million Zweihundertvierunddreißigtausendfünfhundertsiebenundsechzig")]
    [Arguments("-21", "w", "-einundzwanzig")]
    [Arguments("1", "1;o", "1.")]
    [Arguments("25", "1;o", "25.")]
    [Arguments("1000000000000", "w", "1000000000000")]
    [Arguments("5", "1", "5")]
    public async Task Modifiers_Negative_AndDecimalOrdinals(string value, string picture, string expected) =>
        await Assert.That(FormatIntegerHarness.Format(value, picture, Lang)).IsEqualTo(expected);
}
