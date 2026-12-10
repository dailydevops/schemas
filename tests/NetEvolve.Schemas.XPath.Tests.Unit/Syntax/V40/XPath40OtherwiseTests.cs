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

/// <summary>The <c>otherwise</c> operator of XPath 4.0: the first operand when it is not empty, else the second.</summary>
public class XPath40OtherwiseTests
{
    private const string AB = "VariableReference(a) VariableReference(b)";

    [Test]
    [Arguments("$a otherwise $b", "OtherwiseExpression(" + AB + ")")]
    [Arguments(
        "$a otherwise $b otherwise $c",
        "OtherwiseExpression(OtherwiseExpression(" + AB + ") VariableReference(c))"
    )]
    [Arguments("$a || $b otherwise $c", "OtherwiseExpression(StringConcatExpression(" + AB + ") VariableReference(c))")]
    [Arguments(
        "$a otherwise $b = $c",
        "ComparisonExpression<Operator=GeneralEqual>(OtherwiseExpression(" + AB + ") VariableReference(c))"
    )]
    [Arguments(
        "$a and $b otherwise $c",
        "LogicalExpression<Operator=And>(VariableReference(a) OtherwiseExpression(VariableReference(b) VariableReference(c)))"
    )]
    public async Task Parse_Otherwise_FollowsTheGrammarPrecedence(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$a otherwise $b")]
    [Arguments("() otherwise 1")]
    public async Task Parse_Otherwise_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_OtherwiseAsAName_IsStillANameTestInVersion40() =>
        await Assert.That(Tree("otherwise", XPathVersion.V40)).IsEqualTo(Tree("otherwise", XPathVersion.V31));

    [Test]
    [Arguments("() otherwise 2", "integer:2")]
    [Arguments("1 otherwise 2", "integer:1")]
    [Arguments("(1, 2) otherwise 3", "integer:1, integer:2")]
    [Arguments("() otherwise () otherwise 3", "integer:3")]
    [Arguments("() otherwise 'a' || 'b'", "string:ab")]
    [Arguments("0 otherwise 5", "integer:0")]
    public async Task Evaluate_Otherwise_ReturnsTheFirstNonEmptyOperand(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    public async Task Evaluate_Otherwise_SkipsTheSecondOperandWhenTheFirstIsNotEmpty() =>
        await Assert.That(Run("1 otherwise (1 div 0)")).IsEqualTo("integer:1");

    private static string Run(string expression)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic);
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                XPathStaticContext.Default,
                Flow30Fixture.Registry(),
                out var compiled,
                out diagnostic
            )
        )
        {
            throw new InvalidOperationException(diagnostic.Code);
        }

        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled!.Evaluate(context));
    }
}
