namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using static CastFixture;

/// <summary>The cast to the built-in list types <c>xs:NMTOKENS</c>, <c>xs:IDREFS</c>, and <c>xs:ENTITIES</c> (XPath 3.0 and later).</summary>
public class BuiltInListCastTests
{
    // The result of the expression as the item count or the error code.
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
            return result.Count == 1 && result[0].TryGetBoolean(out var boolean)
                ? (boolean ? "true" : "false")
                : $"count:{result.Count}";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    [Test]
    [Arguments("'a b c' cast as xs:ENTITIES", "count:3")]
    [Arguments("'a b' cast as xs:IDREFS", "count:2")]
    [Arguments("'  a   b\tc\n' cast as xs:NMTOKENS", "count:3")]
    [Arguments("xs:untypedAtomic('a b') cast as xs:NMTOKENS", "count:2")]
    [Arguments("() cast as xs:NMTOKENS?", "count:0")]
    [Arguments("'a b c' castable as xs:ENTITIES", "true")]
    [Arguments("'a b' castable as xs:IDREFS", "true")]
    [Arguments("'a b' castable as xs:NMTOKENS", "true")]
    [Arguments("'' castable as xs:NMTOKENS", "false")]
    [Arguments("'a 1b' castable as xs:IDREFS", "false")]
    [Arguments("'a b:c' castable as xs:ENTITIES", "false")]
    [Arguments("1 castable as xs:NMTOKENS", "false")]
    [Arguments("'' cast as xs:NMTOKENS", "FORG0001")]
    [Arguments("'a 1b' cast as xs:IDREFS", "FORG0001")]
    [Arguments("1 cast as xs:NMTOKENS", "XPTY0004")]
    public async Task InXPath31_CastSplitsAtWhiteSpaceAndChecksEveryItem(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("'a b' cast as xs:NMTOKENS")]
    [Arguments("'a b' castable as xs:IDREFS")]
    public async Task InXPath20_TheTypeIsNotATarget(string expression) =>
        await Assert.That(Run(expression, XPathVersion.V20)).IsEqualTo("XPST0051");
}
