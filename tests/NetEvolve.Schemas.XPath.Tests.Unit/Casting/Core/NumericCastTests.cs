namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static CastFixture;

/// <summary>Casting to and constructing <c>xs:numeric</c> (XPath 3.1): a numeric value keeps its type, any other value becomes <c>xs:double</c>.</summary>
public class NumericCastTests
{
    private static string Run(string expression, XPathVersion version = XPathVersion.V31)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), out var syntax, out _);
        var statics = Statics.ToBuilder().WithVersion(version).Build();
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                statics,
                Registry(),
                out var compiled,
                out var diagnostic
            )
        )
        {
            return diagnostic.Code;
        }

        try
        {
            using var context = new XPathEvaluationContext();
            var result = compiled!.Evaluate(context);
            return result.Count == 1 ? Render(result[0]) : $"count:{result.Count}";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    [Test]
    [Arguments("xs:numeric('12') instance of xs:double", "boolean:true")]
    [Arguments("xs:numeric('12.5e2') instance of xs:double", "boolean:true")]
    [Arguments("xs:numeric('12.5f2')", "FORG0001")]
    [Arguments("'12.5' castable as xs:numeric", "boolean:true")]
    [Arguments("'12.5.7' castable as xs:numeric", "boolean:false")]
    [Arguments("17 cast as xs:numeric instance of xs:integer", "boolean:true")]
    [Arguments("17.2 cast as xs:numeric instance of xs:decimal", "boolean:true")]
    [Arguments("xs:float(1e3) cast as xs:numeric instance of xs:float", "boolean:true")]
    [Arguments("xs:short(256) cast as xs:numeric instance of xs:short", "boolean:true")]
    [Arguments("xs:boolean('true') cast as xs:numeric instance of xs:double", "boolean:true")]
    [Arguments("'12' cast as xs:numeric", "double:12")]
    [Arguments("'12.5' cast as xs:numeric", "double:12.5")]
    public async Task Numeric_CastConstructAndCastable(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(XPathVersion.V20, "XPST0051")]
    [Arguments(XPathVersion.V30, "XPST0051")]
    public async Task Numeric_BeforeXPath31_IsNotAType(XPathVersion version, string code)
    {
        await Assert.That(Run("'1' cast as xs:numeric", version)).IsEqualTo(code);
        await Assert.That(Run("xs:numeric('1')", version)).IsEqualTo("XPST0017");
    }
}
