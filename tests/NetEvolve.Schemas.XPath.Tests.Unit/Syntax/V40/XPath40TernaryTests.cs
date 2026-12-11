namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Flow30;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The ternary conditional <c>C ?? T !! E</c> of XPath 4.0, a synonym of <c>if (C) then T else E</c>.</summary>
public class XPath40TernaryTests
{
    [Test]
    [Arguments("$a ?? $b !! $c", "IfExpression(VariableReference(a) VariableReference(b) VariableReference(c))")]
    [Arguments(
        "$a ?? $b !! $c ?? $d !! $e",
        "IfExpression(VariableReference(a) VariableReference(b) IfExpression(VariableReference(c) VariableReference(d) VariableReference(e)))"
    )]
    [Arguments(
        "$a or $b ?? $c !! $d",
        "IfExpression(LogicalExpression<Operator=Or>(VariableReference(a) VariableReference(b)) VariableReference(c) VariableReference(d))"
    )]
    public async Task Parse_Ternary_BuildsAnIfExpression(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$a ?? $b !! $c")]
    [Arguments("1 ?? 2 !! 3")]
    public async Task Parse_Ternary_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$a ?? $b")]
    [Arguments("$a !! $b")]
    public async Task Parse_TernaryWithoutBothParts_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("1 = 1 ?? 1 !! 2", "integer:1")]
    [Arguments("1 = 2 ?? 1 !! 2", "integer:2")]
    [Arguments("1 = 2 ?? 1 !! (1 = 1 ?? 3 !! 4)", "integer:3")]
    [Arguments("1 = 1 ?? 1 !! (1 div 0)", "integer:1")]
    public async Task Evaluate_Ternary_PicksTheMatchingBranch(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    private static string Run(string expression)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                XPathStaticContext.Default,
                Flow30Fixture.Registry(),
                out var compiled,
                out var diagnostic
            )
        )
        {
            throw new InvalidOperationException(diagnostic.Code);
        }

        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled!.Evaluate(context));
    }
}
