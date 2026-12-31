namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arrow;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The method call of XPath 4.0: <c>$m =?&gt; f(args)</c> looks <c>f</c> up in the map <c>$m</c> and calls it with <c>$m</c> first.</summary>
public class XPath40MethodCallTests
{
    [Test]
    [Arguments("$m =?> f()")]
    [Arguments("$m =?> f(1, 2)")]
    [Arguments("$m=?>f()")]
    public async Task Parse_MethodCall_InVersion40_Succeeds(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).StartsWith("ForExpression(");

    [Test]
    [Arguments("$m =?> f()")]
    [Arguments("$m =?> f(1)")]
    public async Task Parse_MethodCall_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$m =?> ")]
    [Arguments("$m =?> f")]
    [Arguments("$m =?> 1()")]
    [Arguments("$m =?> $f()")]
    [Arguments("$m =?> p:f()")]
    public async Task Parse_MalformedMethodCall_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_ArrowOperators_AreUnchangedInVersion40()
    {
        await Assert.That(Tree("$x => f()", XPathVersion.V40)).IsEqualTo(Tree("$x => f()", XPathVersion.V31));
        await Assert.That(Tree("$x =!> f()", XPathVersion.V40)).Contains("ArrowExpression(ContextItemExpression f)");
    }

    [Test]
    [Arguments("let $m := map { 'double': function($self, $x) { $x * 2 } } return $m =?> double(21)", "integer:42")]
    [Arguments("let $m := map { 'n': 5, 'get': function($self) { $self?n } } return $m =?> get()", "integer:5")]
    [Arguments(
        "let $m := map { 'n': 5, 'add': function($self, $x) { map { 'n': $self?n + $x, 'add': $self?add } } } return $m =?> add(1) =?> add(2) ?n",
        "integer:8"
    )]
    [Arguments("let $m := map { 'f': function($self) { 1 } } return $m =?> f() + 1", "integer:2")]
    public async Task Evaluate_MethodCall_PassesTheMapAsTheFirstArgument(string expression, string expected)
    {
        var compiled = ArrowFixture.TryCompile(expression, XPathVersion.V40, out _);
        using var context = new XPathEvaluationContext();

        await Assert.That(compiled).IsNotNull();
        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map { 'g': function($self) { 1 } } =?> f()")]
    [Arguments("map { } =?> f()")]
    public async Task Evaluate_MethodCallWithAMissingKey_IsTheEmptySequence(string expression) =>
        await Assert.That(MapFixture.Run(expression, XPathVersion.V40)).IsEqualTo("()");

    [Test]
    public async Task Evaluate_MethodCallOnAnItemThatIsNotAMap_IsXPTY0004() =>
        await Assert.That(ArrowFixture.Diagnose("1 =?> f()", XPathVersion.V40).QName.LocalName).IsEqualTo("XPTY0004");

    [Test]
    [Arguments(
        "let $m := map { 'n': 1, 'get': function($self) { $self?n } } return string-join(($m, map { 'n': 2, 'get': $m?get }) =?> get() ! string(), ',')",
        "string:1,2"
    )]
    [Arguments("count(() =?> f())", "integer:0")]
    [Arguments(
        "let $m := map { 'add': function($self, $x) { $x + 1 } } return sum(($m, $m) =?> add($m =?> add(1)))",
        "integer:6"
    )]
    [Arguments(
        "let $m := map { 'add': function($self, $x) { $x } } return sum((1 to 2) ! (($m, $m) =?> add(.)))",
        "integer:6"
    )]
    [Arguments(
        "let $m := map { 'me': function($self) { $self } } return count(($m, $m) =?> me() =?> me())",
        "integer:2"
    )]
    public async Task Evaluate_MethodCallOnASequence_AppliesItToEachMap(string expression, string expected)
    {
        var compiled = ArrowFixture.TryCompile(expression, XPathVersion.V40, out _);
        using var context = new XPathEvaluationContext();

        await Assert.That(compiled).IsNotNull();
        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("[1] =?> f()")]
    [Arguments("(map { 'f': function($self) { 1 } }, 1) =?> f()")]
    public async Task Evaluate_MethodCallOnASequenceWithANonMap_IsXPTY0004(string expression) =>
        await Assert.That(ArrowFixture.Diagnose(expression, XPathVersion.V40).QName.LocalName).IsEqualTo("XPTY0004");

    [Test]
    public async Task Parse_MethodCallFollowedByAnArrow_AppliesTheArrowToTheResult() =>
        await Assert.That(Tree("$m =?> f() => g()", XPathVersion.V40)).StartsWith("ArrowExpression(ForExpression(");
}
