namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arrow;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The mapping arrow of XPath 4.0: <c>E =!&gt; f(args)</c> applies <c>f</c> to each item of <c>E</c> in turn.</summary>
public class XPath40MappingArrowTests
{
    [Test]
    [Arguments("$x =!> f()", "SimpleMapExpression(VariableReference(x) ArrowExpression(ContextItemExpression f))")]
    [Arguments(
        "$x =!> f(1)",
        "SimpleMapExpression(VariableReference(x) ArrowExpression(ContextItemExpression f IntegerLiteral<Lexeme=1>))"
    )]
    [Arguments(
        "$x =!> $f(1)",
        "SimpleMapExpression(VariableReference(x) ArrowExpression(ContextItemExpression VariableReference(f) IntegerLiteral<Lexeme=1>))"
    )]
    [Arguments(
        "$x =!> f() =!> g()",
        "SimpleMapExpression(SimpleMapExpression(VariableReference(x) ArrowExpression(ContextItemExpression f)) ArrowExpression(ContextItemExpression g))"
    )]
    [Arguments(
        "$x =!> f() => g()",
        "ArrowExpression(SimpleMapExpression(VariableReference(x) ArrowExpression(ContextItemExpression f)) g)"
    )]
    public async Task Parse_MappingArrow_IsASimpleMapOverTheArrowedContextItem(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$x =!> f()")]
    [Arguments("$x =!> f() =!> g()")]
    public async Task Parse_MappingArrow_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_SequenceArrow_IsUnchangedInVersion40() =>
        await Assert.That(Tree("$x => f()", XPathVersion.V40)).IsEqualTo(Tree("$x => f()", XPathVersion.V31));

    [Test]
    public async Task Parse_MappingArrowWithoutATarget_FailsWithXPST0003()
    {
        var diagnostic = Diagnose("$x =!> ", XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("(1, 2, 3) =!> abs()", "integer:1, integer:2, integer:3")]
    [Arguments("(-1, 2) =!> abs()", "integer:1, integer:2")]
    [Arguments("('a', 'bc') =!> string-length()", "integer:1, integer:2")]
    [Arguments("('a', 'bc') =!> upper-case() =!> string-length()", "integer:1, integer:2")]
    [Arguments("('a', 'bc') =!> substring(2)", "string:, string:c")]
    [Arguments("() =!> abs()", "()")]
    [Arguments("(1, 2, 3) => count()", "integer:3")]
    [Arguments("(1, 2, 3) =!> count()", "integer:1, integer:1, integer:1")]
    public async Task Evaluate_MappingArrow_AppliesTheFunctionToEachItem(string expression, string expected)
    {
        var compiled = ArrowFixture.TryCompile(expression, XPathVersion.V40, out _);
        using var context = new XPathEvaluationContext();

        await Assert.That(compiled).IsNotNull();
        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo(expected);
    }
}
