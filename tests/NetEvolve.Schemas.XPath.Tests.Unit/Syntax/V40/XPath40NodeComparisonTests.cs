namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The XPath 4.0 node comparisons <c>is-not</c>, <c>precedes-or-is</c>, and <c>follows-or-is</c>.</summary>
public class XPath40NodeComparisonTests
{
    private static readonly XPathQName Earlier = new(string.Empty, "earlier");
    private static readonly XPathQName Same = new(string.Empty, "same");
    private static readonly XPathQName Later = new(string.Empty, "later");
    private static readonly XPathQName Absent = new(string.Empty, "absent");

    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithVariable(Earlier)
        .WithVariable(Same)
        .WithVariable(Later)
        .WithVariable(Absent)
        .Build();

    // $earlier and $same are the same node; $later follows both in document order.
    private static string Result(string expression)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not parse: {diagnostic.Code}");
        }

        var registry = ArithmeticFixture.Registry(ArithmeticFixture.Table());
        ComparisonLowerings.Register(registry, ComparisonFixture.Table());
        if (!ExpressionCompiler.TryCompile(syntax!, expression, Statics, registry, out var compiled, out diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not compile: {diagnostic.Code}");
        }

        var tree = new CountingTree(5);
        using var context = new XPathEvaluationContext();
        context.Variables.Set(Earlier, XdmItem.FromNode(tree.At(1)));
        context.Variables.Set(Same, XdmItem.FromNode(tree.At(1)));
        context.Variables.Set(Later, XdmItem.FromNode(tree.At(3)));
        context.Variables.Set(Absent, XdmSequence.Empty);
        return ComparisonFixture.Outcome(() => compiled!.Evaluate(context));
    }

    [Test]
    [Arguments("$a is-not $b", (int)ComparisonOperator.NodeIsNot)]
    [Arguments("$a precedes-or-is $b", (int)ComparisonOperator.NodePrecedesOrIs)]
    [Arguments("$a follows-or-is $b", (int)ComparisonOperator.NodeFollowsOrIs)]
    public async Task Parse_Operator_BuildsTheComparison(string text, int expected)
    {
        var parsed = XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out var syntax, out _);

        await Assert.That(parsed).IsTrue();
        await Assert.That(((ComparisonExpression)syntax!).Operator).IsEqualTo((ComparisonOperator)expected);
    }

    [Test]
    [Arguments("$a is-not $b")]
    [Arguments("$a precedes-or-is $b")]
    [Arguments("$a follows-or-is $b")]
    public async Task Parse_Operator_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("is-not")]
    [Arguments("precedes-or-is/follows-or-is")]
    public async Task Parse_OperatorSpelling_InVersion31_StaysAName(string text) =>
        await Assert.That(Tree(text, XPathVersion.V31)).DoesNotStartWith("ERROR");

    [Test]
    [Arguments("is-not")]
    [Arguments("precedes-or-is/follows-or-is")]
    public async Task Parse_OperatorSpelling_AsNames_InVersion40_StaysAName(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(Tree(text, XPathVersion.V31));

    [Test]
    [Arguments("$earlier is-not $later", "true")]
    [Arguments("$earlier is-not $same", "false")]
    [Arguments("$earlier precedes-or-is $later", "true")]
    [Arguments("$earlier precedes-or-is $same", "true")]
    [Arguments("$later precedes-or-is $earlier", "false")]
    [Arguments("$later follows-or-is $earlier", "true")]
    [Arguments("$earlier follows-or-is $same", "true")]
    [Arguments("$earlier follows-or-is $later", "false")]
    [Arguments("$absent is-not $earlier", "()")]
    [Arguments("$earlier precedes-or-is $absent", "()")]
    [Arguments("$absent follows-or-is $absent", "()")]
    [Arguments("1 is-not $earlier", "XPTY0004")]
    public async Task Evaluate_Operator_OnSameEarlierAndLaterNodes(string expression, string expected) =>
        await Assert.That(Result(expression)).IsEqualTo(expected);
}
