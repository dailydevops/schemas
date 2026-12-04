namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;

/// <summary><c>fn:min</c> and <c>fn:max</c> over <c>xs:hexBinary</c> and <c>xs:base64Binary</c> (F&amp;O 3.1, 14.4): ordered as octet sequences from XPath 3.1 only.</summary>
public class ExtremumBinaryTests
{
    private static string Run(XPathVersion version, string expression)
    {
        var statics = ApiFixture.Builder().WithVersion(version).Build();
        var result = XPathExpression.TryCompile(expression, statics, XPathEngine.AllSlots);

        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext();
        var outcome = result.Expression!.TryEvaluate(context);

        return outcome.Status == XPathEvaluationStatus.Ok
            ? ApiFixture.Render(outcome.Value)
            : $"error:{outcome.Diagnostic.Code}";
    }

    [Test]
    [Arguments("string(min((xs:hexBinary('0B'), xs:hexBinary('0A'), xs:hexBinary('0C'))))", "0A")]
    [Arguments("string(max((xs:hexBinary('0B'), xs:hexBinary('0A'), xs:hexBinary('0C'))))", "0C")]
    [Arguments("string(min((xs:hexBinary('0A00'), xs:hexBinary('0A'))))", "0A")]
    [Arguments("string(max((xs:hexBinary('0A00'), xs:hexBinary('0A'))))", "0A00")]
    [Arguments("string(max(xs:hexBinary('FF')))", "FF")]
    [Arguments("string(min((xs:base64Binary('AAAB'), xs:base64Binary('AAAA'))))", "AAAA")]
    [Arguments("string(max((xs:base64Binary('AAAB'), xs:base64Binary('AAAA'))))", "AAAB")]
    [Arguments("string(min(()))", "")]
    [Arguments("string(max(()))", "")]
    public async Task XPath31_OrdersTheOctets(string expression, string expected) =>
        await Assert.That(Run(XPathVersion.V31, expression)).IsEqualTo(expected);

    [Test]
    [Arguments(XPathVersion.V20, "min((xs:hexBinary('0B'), xs:hexBinary('0A')))")]
    [Arguments(XPathVersion.V20, "max((xs:base64Binary('AAAB'), xs:base64Binary('AAAA')))")]
    [Arguments(XPathVersion.V30, "min((xs:hexBinary('0B'), xs:hexBinary('0A')))")]
    [Arguments(XPathVersion.V30, "max((xs:base64Binary('AAAB'), xs:base64Binary('AAAA')))")]
    [Arguments(XPathVersion.V31, "min((xs:hexBinary('0B'), xs:base64Binary('AAAA')))")]
    [Arguments(XPathVersion.V31, "max((xs:hexBinary('0B'), 1))")]
    [Arguments(XPathVersion.V31, "max((1, xs:hexBinary('0B')))")]
    public async Task OtherCases_RaiseFORG0006(XPathVersion version, string expression) =>
        await Assert.That(Run(version, expression)).IsEqualTo("error:FORG0006");
}
