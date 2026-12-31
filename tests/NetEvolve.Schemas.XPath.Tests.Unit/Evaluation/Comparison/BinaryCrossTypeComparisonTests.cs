namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Comparison;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// XPath 4.0 compares <c>xs:hexBinary</c> and <c>xs:base64Binary</c> values with each other: both types have the same value space, a
/// sequence of octets, so the value and general comparisons treat equal octets as equal and order the values by their octets. Under XPath
/// 3.1 and lower the mixed operands stay XPTY0004.
/// </summary>
public class BinaryCrossTypeComparisonTests
{
    [Test]
    [Arguments("xs:base64Binary(xs:hexBinary('03')) eq xs:hexBinary('03')", "boolean:True")]
    [Arguments("xs:hexBinary('03') eq xs:base64Binary(xs:hexBinary('03'))", "boolean:True")]
    [Arguments("xs:base64Binary('') eq xs:hexBinary('')", "boolean:True")]
    [Arguments("xs:hexBinary('') eq xs:base64Binary('')", "boolean:True")]
    [Arguments("xs:base64Binary(xs:hexBinary('03')) ne xs:hexBinary('04')", "boolean:True")]
    [Arguments("xs:base64Binary(xs:hexBinary('03')) ne xs:hexBinary('03')", "boolean:False")]
    [Arguments("xs:base64Binary('') le xs:hexBinary('')", "boolean:True")]
    [Arguments("xs:base64Binary('') lt xs:hexBinary('FF')", "boolean:True")]
    [Arguments("xs:base64Binary('') le xs:hexBinary('FF')", "boolean:True")]
    [Arguments("xs:base64Binary('/w==') le xs:hexBinary('FF')", "boolean:True")]
    [Arguments("xs:base64Binary('/w==') lt xs:hexBinary('FF')", "boolean:False")]
    [Arguments("xs:hexBinary('FF') ge xs:base64Binary('/w==')", "boolean:True")]
    [Arguments("xs:hexBinary('FF01') gt xs:base64Binary('/w==')", "boolean:True")]
    [Arguments("xs:hexBinary('FF') gt xs:base64Binary('/w==')", "boolean:False")]
    [Arguments("xs:base64Binary('/w==') = xs:hexBinary('FF')", "boolean:True")]
    [Arguments("xs:base64Binary('/w==') != xs:hexBinary('FF')", "boolean:False")]
    [Arguments("xs:base64Binary('/w==') < xs:hexBinary('FF01')", "boolean:True")]
    [Arguments("xs:hexBinary('FF01') > xs:base64Binary('/w==')", "boolean:True")]
    [Arguments("(xs:hexBinary('00'), xs:hexBinary('FF')) = xs:base64Binary('/w==')", "boolean:True")]
    [Arguments("xs:hexBinary('FF') <= xs:hexBinary('FF')", "boolean:True")]
    [Arguments(
        "string-join(sort((xs:hexBinary('FF01'), xs:base64Binary('/w=='))) ! (if (. instance of xs:base64Binary) then 'b' else 'h'))",
        "string:bh"
    )]
    public async Task Comparison_UnderXPath40_ComparesTheOctets(string expression, string expected) =>
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:base64Binary(xs:hexBinary('03')) eq xs:hexBinary('03')", XPathVersion.V31)]
    [Arguments("xs:base64Binary('') le xs:hexBinary('')", XPathVersion.V31)]
    [Arguments("xs:base64Binary('') lt xs:hexBinary('FF')", XPathVersion.V30)]
    [Arguments("xs:base64Binary('/w==') = xs:hexBinary('FF')", XPathVersion.V31)]
    public async Task Comparison_UnderXPath31AndLower_StaysXPTY0004(string expression, XPathVersion version) =>
        await Assert.That(Code(expression, version)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("xs:hexBinary('FF') lt xs:hexBinary('FF01')", XPathVersion.V31, "boolean:True")]
    [Arguments("xs:hexBinary('FF') eq xs:hexBinary('FF')", XPathVersion.V30, "boolean:True")]
    [Arguments("xs:base64Binary('/w==') eq xs:base64Binary('/w==')", XPathVersion.V31, "boolean:True")]
    public async Task Comparison_OfOneBinaryType_IsUnchanged(
        string expression,
        XPathVersion version,
        string expected
    ) => await Assert.That(Run(expression, version)).IsEqualTo(expected);

    private static string Run(string expression, XPathVersion version) =>
        ArithmeticFixture.Describe(Evaluate(expression, version));

    private static string Code(string expression, XPathVersion version)
    {
        try
        {
            _ = Evaluate(expression, version);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static XdmSequence Evaluate(string expression, XPathVersion version)
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not parse: {diagnostic.Code}");
        }

        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            context,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        using var evaluation = new XPathEvaluationContext();
        return (compiled ?? throw new XPathException(diagnostic)).Evaluate(evaluation);
    }
}
