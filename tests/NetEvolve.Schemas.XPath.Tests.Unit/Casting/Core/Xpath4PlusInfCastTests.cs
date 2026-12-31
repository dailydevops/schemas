namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;

/// <summary>XPath 4.0 follows XSD 1.1, so <c>+INF</c> is a float and a double; the earlier versions keep the XSD 1.0 rule (#3420).</summary>
public class Xpath4PlusInfCastTests
{
    // The public compiler enables XPath 2.0 only, so the expression is bound through the production registry.
    private static string Run(string expression, XPathVersion version, bool unbounded = false)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var diagnostic))
        {
            return diagnostic.QName.LocalName;
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithUnboundedTemporal(unbounded)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out diagnostic
            )
        )
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        try
        {
            return ArithmeticFixture.Describe(compiled!.Evaluate(context));
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    [Arguments("string(xs:double('+INF'))")]
    [Arguments("string(xs:float('+INF'))")]
    [Arguments("string('+INF' cast as xs:double)")]
    [Arguments("string(' +INF ' cast as xs:float?)")]
    [Arguments("string(xs:untypedAtomic('+INF') cast as xs:double)")]
    [Arguments("string(xs:double#1('+INF'))")]
    [Arguments("string(function-lookup(xs:QName('xs:float'), 1)('+INF'))")]
    [Arguments("'+INF' ! string(xs:double())")]
    [Arguments("string(xs:numeric('+INF'))")]
    [Arguments("string('+INF' cast as xs:numeric)")]
    [Arguments("string('+INF' cast as (xs:double | xs:boolean))")]
    public async Task Version40_CastsPlusInf(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using (Assert.Multiple())
        {
            await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo("string:INF");
            await Assert.That(Run(expression, XPathVersion.V40, unbounded: true)).IsEqualTo("string:INF");
        }
    }

    [Test]
    [Arguments("string('+INF' castable as xs:double)", XPathVersion.V40, "string:true")]
    [Arguments("string('+INF' castable as xs:float)", XPathVersion.V40, "string:true")]
    [Arguments("string('+INF' castable as xs:decimal)", XPathVersion.V40, "string:false")]
    [Arguments("string('+ INF' castable as xs:double)", XPathVersion.V40, "string:false")]
    [Arguments("string(xs:decimal('+INF'))", XPathVersion.V40, "FORG0001")]
    [Arguments("string('+INF' castable as xs:double)", XPathVersion.V31, "string:false")]
    [Arguments("string(xs:double('+INF'))", XPathVersion.V31, "FORG0001")]
    [Arguments("string(xs:float('+INF'))", XPathVersion.V20, "FORG0001")]
    [Arguments("string(xs:double#1('+INF'))", XPathVersion.V31, "FORG0001")]
    public async Task OtherTargetsAndVersions_AreUnchanged(
        string expression,
        XPathVersion version,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, version)).IsEqualTo(expected);
    }
}
