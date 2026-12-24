namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The XPath 4.0 chaining of for and let clauses without an intermediate <see langword="return"/>
/// (production ForLetReturn: another for or let expression, or a return clause).
/// </summary>
public class XPath40ForLetChainTests
{
    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .Build();

    [Test]
    [Arguments("for $i in 1 for $j in 2 return $i", "ForExpression(")]
    [Arguments("for $i in 1 let $j := 2 return $i", "ForExpression(")]
    [Arguments("let $j := 2 for $i in 1 return $i", "LetExpression(")]
    [Arguments("let $i := 1 let $j := 2 return $i", "LetExpression(")]
    [Arguments("for $i in 1, $k in 3 let $j := 2 for $m in 4 return $i", "ForExpression(")]
    public async Task Parse_ChainedClauses_AreParsedUnderV40(string text, string prefix) =>
        await Assert.That(Tree(text, XPathVersion.V40)).StartsWith(prefix);

    [Test]
    [Arguments("for $i in 1 for $j in 2 return $i")]
    [Arguments("for $i in 1 let $j := 2 return $i")]
    [Arguments("let $j := 2 for $i in 1 return $i")]
    [Arguments("let $i := 1 let $j := 2 return $i")]
    public async Task Parse_ChainedClauses_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("for $i in 1 for $j in 2")]
    [Arguments("for $i in 1 let $j := 2")]
    [Arguments("let $i := 1 for $j in 2")]
    public async Task Parse_ChainedClausesWithoutReturn_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("for $i in (1, 2) for $j in (10, 20) return $i + $j", "integer:11, integer:21, integer:12, integer:22")]
    [Arguments("for $i in (1, 2) let $j := $i * 10 return $i + $j", "integer:11, integer:22")]
    [Arguments("let $j := 5 for $i in (1, 2) return $i + $j", "integer:6, integer:7")]
    [Arguments("let $i := 1 let $j := $i + 1 return $i + $j", "integer:3")]
    [Arguments("for $i in (1, 2) for $j in 1 to $i return $i * 10 + $j", "integer:11, integer:21, integer:22")]
    [Arguments(
        "let $a := 1 for $i in ($a, $a + 1) let $b := $i * 2 for $j in ($b, $b + 1) return $j",
        "integer:2, integer:3, integer:4, integer:5"
    )]
    public async Task Evaluate_ChainedClauses_ALaterClauseSeesTheEarlierVariables(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $x := 1 let $x := $x + 1 return $x", "integer:2")]
    [Arguments("for $x in (1, 2) let $x := $x * 10 return $x", "integer:10, integer:20")]
    [Arguments("let $x := 'outer' for $x in (1, 2) return $x", "integer:1, integer:2")]
    [Arguments("for $x in 1 for $x in 2 return $x", "integer:2")]
    [Arguments("let $x := 'outer' return (for $i in 1 let $x := 'inner' return $x, $x)", "string:inner, string:outer")]
    public async Task Evaluate_ChainedClauses_ALaterVariableHidesAnEarlierOne(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    public async Task Evaluate_ChainedClauses_AreEquivalentToTheNestedForm() =>
        await Assert
            .That(Run("for $i in (1, 2) let $j := $i + 1 for $k in ($j, $j) return $k"))
            .IsEqualTo(Run("for $i in (1, 2) return let $j := $i + 1 return for $k in ($j, $j) return $k"));

    private static string Run(string expression)
    {
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(Compile(expression).Evaluate(context));
    }

    private static CompiledExpression Compile(string expression)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException(diagnostic.QName.LocalName);
        }

        return ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            Statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        )
            ? compiled!
            : throw new InvalidOperationException(diagnostic.QName.LocalName);
    }
}
