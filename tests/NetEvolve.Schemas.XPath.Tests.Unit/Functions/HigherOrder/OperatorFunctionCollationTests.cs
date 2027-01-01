namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;

/// <summary>
/// The function item of <c>fn:op</c> compares strings with the default collation of the static context of the call (Functions and
/// Operators 4.0, <c>fn:op</c>), as the operator expression itself does, not with the codepoint collation.
/// </summary>
public class OperatorFunctionCollationTests
{
    private const string CaseInsensitive =
        "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    [Test]
    [Arguments("op('eq')('fred', 'FRED')", "boolean:True")]
    [Arguments("op('=')('fred', 'FRED')", "boolean:True")]
    [Arguments("op('ne')('fred', 'FRED')", "boolean:False")]
    [Arguments("op('lt')('a', 'B')", "boolean:True")]
    [Arguments("op('ge')('b', 'A')", "boolean:True")]
    [Arguments("for-each-pair(('a', 'b'), ('A', 'C'), op('eq'))", "boolean:True, boolean:False")]
    [Arguments("'fred' eq 'FRED'", "boolean:True")]
    public async Task Operator_UsesTheDefaultCollationOfTheStaticContext(string expression, string expected) =>
        await Assert.That(Run(expression, CaseInsensitive)).IsEqualTo(expected);

    [Test]
    [Arguments("op('eq')('fred', 'FRED')", "boolean:False")]
    [Arguments("op('lt')('a', 'B')", "boolean:False")]
    [Arguments("op('eq')('fred', 'fred')", "boolean:True")]
    public async Task Operator_WithTheCodepointCollation_ComparesCodepoints(string expression, string expected) =>
        await Assert.That(Run(expression, Codepoint)).IsEqualTo(expected);

    [Test]
    public async Task Operator_InAnotherStaticContext_IsNotAffectedByAnEarlierCall()
    {
        await Assert.That(Run("op('eq')('fred', 'FRED')", CaseInsensitive)).IsEqualTo("boolean:True");
        await Assert.That(Run("op('eq')('fred', 'FRED')", Codepoint)).IsEqualTo("boolean:False");
        await Assert.That(Run("op('eq')('fred', 'FRED')", CaseInsensitive)).IsEqualTo("boolean:True");
    }

    private static string Run(string expression, string collation)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithDefaultCollation(collation)
            .Build();
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out var diagnostic
            )
        )
        {
            throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        }

        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled!.Evaluate(context));
    }
}
