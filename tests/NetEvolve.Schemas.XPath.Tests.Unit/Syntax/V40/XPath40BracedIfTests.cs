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

/// <summary>The braced conditional of XPath 4.0: <c>if (C) { T }</c> is <c>if (C) then T else ()</c>.</summary>
public class XPath40BracedIfTests
{
    [Test]
    [Arguments("if ($a) { $b }", "IfExpression(VariableReference(a) VariableReference(b) ParenthesizedExpression)")]
    [Arguments("if ($a) { }", "IfExpression(VariableReference(a) ParenthesizedExpression ParenthesizedExpression)")]
    [Arguments(
        "if ($a) { $b, $c }",
        "IfExpression(VariableReference(a) SequenceExpression(VariableReference(b) VariableReference(c)) ParenthesizedExpression)"
    )]
    public async Task Parse_BracedIf_IsThenWithAnEmptyElse(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    public async Task Parse_UnbracedIf_IsUnchangedInVersion40() =>
        await Assert
            .That(Tree("if ($a) then $b else $c", XPathVersion.V40))
            .IsEqualTo(Tree("if ($a) then $b else $c", XPathVersion.V31));

    [Test]
    [Arguments("if ($a) { $b }")]
    [Arguments("if (1) { 2 }")]
    public async Task Parse_BracedIf_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("if (1 = 1) { 'a' }", "string:a")]
    [Arguments("if (1 = 2) { 'a' }", "()")]
    [Arguments("if (1 = 1) { 1, 2 }", "integer:1, integer:2")]
    [Arguments("if (1 = 1) { }", "()")]
    [Arguments("(if (1 = 2) { 1 }) + 1", "()")]
    public async Task Evaluate_BracedIf_YieldsTheBranchOrTheEmptySequence(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    public async Task Evaluate_BracedIf_DoesNotEvaluateTheBranchWhenTheConditionIsFalse() =>
        await Assert.That(Run("if (1 = 2) { 1 div 0 }")).IsEqualTo("()");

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
