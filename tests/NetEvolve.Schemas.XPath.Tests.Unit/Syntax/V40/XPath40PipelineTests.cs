namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The pipeline of XPath 4.0: <c>E1 -&gt; E2</c> evaluates <c>E2</c> once with the whole value of <c>E1</c> as the context value.</summary>
public class XPath40PipelineTests
{
    [Test]
    [Arguments("$x -> f()", "SimpleMapExpression(VariableReference(x) FunctionCall(f))")]
    [Arguments(
        "$x -> f() -> g()",
        "SimpleMapExpression(SimpleMapExpression(VariableReference(x) FunctionCall(f)) FunctionCall(g))"
    )]
    public async Task Parse_Pipeline_IsALeftAssociativeFixedFocusMap(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    // The XPath 4.0 draft: CastExpr ::= PipelineExpr ("cast" "as" CastTarget)?, PipelineExpr ::= ArrowExpr ("->" ArrowExpr)*,
    // ArrowExpr ::= UnaryExpr (("=>" | "=!>") ArrowTarget)*, so the pipeline sits between the type operators and the arrow.
    [Test]
    [Arguments(
        "$x -> f() cast as xs:string",
        "CastExpression(SimpleMapExpression(VariableReference(x) FunctionCall(f)) SingleType<AllowsEmpty=False>(xs:string))"
    )]
    [Arguments(
        "$x -> f() instance of xs:string",
        "InstanceOfExpression(SimpleMapExpression(VariableReference(x) FunctionCall(f)) SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:string)))"
    )]
    [Arguments(
        "-$x -> f()",
        "SimpleMapExpression(UnaryExpression<Operator=Minus>(VariableReference(x)) FunctionCall(f))"
    )]
    [Arguments(
        "$x ! f() -> g()",
        "SimpleMapExpression(SimpleMapExpression(VariableReference(x) FunctionCall(f)) FunctionCall(g))"
    )]
    public async Task Parse_Pipeline_SitsBetweenTheTypeOperatorsAndTheArrow(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$x -> f()")]
    [Arguments("$x -> f() -> g()")]
    public async Task Parse_Pipeline_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_PipelineWithoutARightOperand_FailsWithXPST0003()
    {
        var diagnostic = Diagnose("$x -> ", XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("(1, 2, 3) -> count(.)", "integer:3")]
    [Arguments("(1, 2, 3) -> sum(.)", "integer:6")]
    [Arguments("() -> count(.)", "integer:0")]
    [Arguments("(1, 2, 3) -> (.)", "integer:1, integer:2, integer:3")]
    [Arguments("'abc' -> string-length(.)", "integer:3")]
    [Arguments("(1, 2, 3) -> count(.) -> (. + 1)", "integer:4")]
    [Arguments("(1, 2, 3) -> (position() = 1 and last() = 1)", "boolean:True")]
    [Arguments("1 + 2 -> (. * 2)", "integer:5")]
    [Arguments("(1, 2, 3) -> (. => count())", "integer:3")]
    [Arguments("let $x := (4, 5) return $x -> count(.)", "integer:2")]
    public async Task Evaluate_Pipeline_BindsTheWholeValueAsTheContextValue(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("'a b c' -> tokenize(.) -> count(.) -> concat('count=', .)", "string:count=3")]
    [Arguments("(1 to 4) ! (. * 2) -> sum(.)", "integer:20")]
    [Arguments("(1 to 3) ! (. * 2) -> count(.)", "integer:3")]
    [Arguments("(1, 2) -> count(.) cast as xs:string", "string:2")]
    [Arguments("(1, 2) -> count(.) instance of xs:integer", "boolean:True")]
    [Arguments("-5 -> abs(.)", "integer:5")]
    [Arguments("(3, 1, 2) -> sort(.) => string-join(',')", "string:1,2,3")]
    public async Task Evaluate_Pipeline_FollowsTheSpecificationExamplesAndPrecedence(
        string expression,
        string expected
    ) => await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("(1, 2) -> (. + 1)")]
    [Arguments("(1, 2) -> string-length()")]
    public async Task Evaluate_Pipeline_WithASequence_ForASingleItemOperation_RaisesXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    public async Task Evaluate_Pipeline_RestoresTheOuterFocus() =>
        await Assert
            .That(FunctionItemFixture.Run("(10, 20) ! (((1, 2) -> count(.)) + .)", version: XPathVersion.V40))
            .IsEqualTo("integer:12, integer:22");

    // XPath 4.0: a function whose argument defaults to the context value uses the whole context value of the pipeline.
    [Test]
    [Arguments("(1, 2, 3) -> data()", "integer:1, integer:2, integer:3")]
    [Arguments("(1, 2, 3) -> data() -> string-join(.) -> string-length(.)", "integer:3")]
    [Arguments("() -> data()", "()")]
    [Arguments("() -> string()", "string:")]
    [Arguments("() -> name()", "string:")]
    [Arguments("() -> local-name()", "string:")]
    [Arguments("() -> namespace-uri()", "kind:AnyUri")]
    [Arguments("(1, 2) ! (. * 2) -> data() -> sum(.)", "integer:6")]
    public async Task Evaluate_Pipeline_ContextDefaultingFunction_UsesTheWholeContextValue(
        string expression,
        string expected
    ) => await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("(1, 2) -> name()")]
    [Arguments("(1, 2) -> string()")]
    public async Task Evaluate_Pipeline_ContextDefaultingFunction_WithTwoItems_RaisesXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("(1, 2, 3) => fn { sum(.) }()", "integer:6")]
    [Arguments("(1, 2, 3) => function { count(.) }()", "integer:3")]
    [Arguments("(1, 2, 3) =!> fn { . * 2 }()", "integer:2, integer:4, integer:6")]
    [Arguments("(1, 2, 3) => function($s) { sum($s) }()", "integer:6")]
    public async Task Evaluate_ArrowWithAnInlineFunctionTarget_AppliesTheFunction(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("(1, 2, 3) => fn { sum(.) }()")]
    [Arguments("(1, 2, 3) => function($s) { sum($s) }()")]
    public async Task Parse_ArrowWithAnInlineFunctionTarget_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }
}
