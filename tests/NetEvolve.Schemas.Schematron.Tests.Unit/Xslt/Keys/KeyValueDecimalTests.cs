namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Keys;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The key text of an <c>xs:decimal</c> value: the nearest double of the exact value, the same on every target.</summary>
public class KeyValueDecimalTests
{
    private static string DecimalKey(string lexical)
    {
        var parsed = XsdDecimal.Parse(lexical.AsSpan());
        var item = XdmItem.FromDecimal(parsed.Value);
        var status = XsltKeyValue.TryGetKey(in item, out var key);

        return status == XsltKeyValueStatus.Ok ? key : status.ToString();
    }

    [Test]
    public async Task TryGetKey_ADecimalBeyondTheDoubleRange_IsInfinityAndDoesNotThrow()
    {
        var key = DecimalKey("1" + new string('0', 400));

        await Assert.That(key).IsEqualTo("NInfinity");
    }

    [Test]
    public async Task TryGetKey_ANegativeDecimalBeyondTheDoubleRange_IsNegativeInfinity()
    {
        var key = DecimalKey("-1" + new string('0', 400));

        await Assert.That(key).IsEqualTo("N-Infinity");
    }

    [Test]
    public async Task TryGetKey_ADecimalAndTheDoubleOfTheSameValue_AreOneKey()
    {
        var decimalKey = DecimalKey("0.6822871999174");
        var doubleItem = XdmItem.FromDouble(0.6822871999174);
        XsltKeyValue.TryGetKey(in doubleItem, out var doubleKey);

        await Assert.That(decimalKey).IsEqualTo(doubleKey);
    }

    [Test]
    [Arguments("1", "N1")]
    [Arguments("1.0", "N1")]
    [Arguments("0", "N0")]
    [Arguments("-0.0", "N0")]
    [Arguments("2.5", "N2.5")]
    public async Task TryGetKey_AnIntegralOrFractionalDecimal_TakesTheNumberKey(string lexical, string expected) =>
        await Assert.That(DecimalKey(lexical)).IsEqualTo(expected);
}
