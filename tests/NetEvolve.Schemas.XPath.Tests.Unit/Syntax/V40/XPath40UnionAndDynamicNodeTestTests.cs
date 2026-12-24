namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The XPath 4.0 union node test <c>axis::(a|b)</c> and the dynamic node test <c>axis::{ E }</c>, also after <c>@</c>. The tree is the
/// one of <see cref="PathFixture"/>: document order <c>doc a id lang b1 t1 c pi b2 t2 i x t3 e</c>, with the children <c>b1 c pi b2 e</c>
/// below <c>a</c>.
/// </summary>
public class XPath40UnionAndDynamicNodeTestTests
{
    [Test]
    [Arguments(
        "child::(b|c)",
        "AxisStep<Axis=Child>(UnionNodeTest(NameTest<Kind=QualifiedName,LocalName=b> NameTest<Kind=QualifiedName,LocalName=c>))"
    )]
    [Arguments("child::(b)", "AxisStep<Axis=Child>(UnionNodeTest(NameTest<Kind=QualifiedName,LocalName=b>))")]
    [Arguments(
        "child::(b | text() | *)",
        "UnionNodeTest(NameTest<Kind=QualifiedName,LocalName=b> TextTest NameTest<Kind=AnyName>)"
    )]
    [Arguments("@(id|p:lang)", "AxisStep<Axis=Attribute>(UnionNodeTest(")]
    [Arguments("descendant::(b|c)[1]", "AxisStep<Axis=Descendant>(UnionNodeTest(")]
    [Arguments("child::{'b'}", "AxisStep<Axis=Child>(DynamicNodeTest(StringLiteral")]
    [Arguments("@{'id', 'lang'}", "AxisStep<Axis=Attribute>(DynamicNodeTest(SequenceExpression(")]
    [Arguments("descendant::{$n}[1]", "AxisStep<Axis=Descendant>(DynamicNodeTest(VariableReference(n))")]
    public async Task Parse_TheForm_InVersion40_YieldsAnAxisStep(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).Contains(expected);

    [Test]
    [Arguments("child::(b|c)")]
    [Arguments("@(id|p:lang)")]
    [Arguments("child::{'b'}")]
    [Arguments("@{'id'}")]
    [Arguments("a/descendant::(b)")]
    public async Task Parse_TheForm_InVersion31_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V31).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("child::((a|b)|c)")]
    [Arguments("child::()")]
    [Arguments("child::(a|)")]
    [Arguments("child::(a|{'b'})")]
    [Arguments("child::(1|a)")]
    public async Task Parse_AnInvalidUnion_InVersion40_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V40).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("(a|b)")]
    [Arguments("a/(b|c)")]
    [Arguments("{'a'}")]
    public async Task Parse_WithoutAnAxis_IsNotANodeTestInVersion40(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(Tree(text, XPathVersion.V31));

    [Test]
    [Arguments("child::(b|*)", "b1 b2 e")]
    [Arguments("child::(b|p:e)", "b1 b2 e")]
    [Arguments("child::(b)", "b1 b2")]
    [Arguments("child::(b|b)", "b1 b2")]
    [Arguments("child::(b|processing-instruction())", "b1 pi b2")]
    [Arguments("child::(p:e|comment())", "c e")]
    [Arguments("child::(b|text())", "b1 b2")]
    [Arguments("child::(zz|yy)", "()")]
    [Arguments("child::(b|p:e)[2]", "b2")]
    [Arguments("child::(b|p:e)[last()]", "e")]
    [Arguments("child::(b|p:e)[position() = 1]", "b1")]
    public async Task Evaluate_AUnionNodeTest_SelectsTheNodesOfAnyOperand(string expression, string expected) =>
        await Assert.That(Run(expression, "a")).IsEqualTo(expected);

    [Test]
    [Arguments("child::(b|text())", "b1", "t1")]
    [Arguments("child::(i|text())", "b2", "t2 i t3")]
    [Arguments("child::(*|text())", "b2", "t2 i t3")]
    [Arguments("child::(i|text())[2]", "b2", "i")]
    [Arguments("child::(node())", "b1", "t1")]
    [Arguments("self::(a|b)", "a", "a")]
    [Arguments("self::(b|c)", "a", "()")]
    public async Task Evaluate_AUnionOfNameAndKindTests_MatchesEveryKind(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("preceding-sibling::(b|comment())[1]", "e", "b2")]
    [Arguments("preceding-sibling::(b|comment())[2]", "e", "c")]
    [Arguments("preceding-sibling::(b|comment())[3]", "e", "b1")]
    [Arguments("preceding-sibling::(b|comment())", "e", "b1 c b2")]
    [Arguments("following-sibling::(b|p:e)[1]", "b1", "b2")]
    [Arguments("ancestor::(a|b)[1]", "t1", "b1")]
    public async Task Evaluate_AUnionNodeTestOnAReverseAxis_CountsPositionsInAxisOrder(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("@(id|p:lang)", "a", "id lang")]
    [Arguments("@(id)", "a", "id")]
    [Arguments("@(zz|p:lang)", "a", "lang")]
    [Arguments("attribute::(id|p:lang)", "a", "id lang")]
    [Arguments("@(id|p:lang)", "b1", "()")]
    [Arguments("@{'id', 'lang'}", "a", "id lang")]
    [Arguments("@{'lang'}", "a", "lang")]
    [Arguments("@{'zz'}", "a", "()")]
    public async Task Evaluate_TheAbbreviatedAttributeStep_AcceptsBothForms(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments(".//child::(b|i)", "a", "b1 b2 i")]
    [Arguments(".//child::(b|i)[1]", "a", "b1 i")]
    [Arguments("descendant::(b|i)[1]", "a", "b1")]
    [Arguments("*/child::(i|text())", "a", "t1 t2 i t3")]
    [Arguments("child::(b|p:e) | child::(c|comment())", "a", "b1 c b2 e")]
    [Arguments("child::(b|p:e)/child::(i|text())", "a", "t1 t2 i t3")]
    public async Task Evaluate_AUnionNodeTestInAPath_IsInDocumentOrderWithoutDuplicates(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("child::{'b'}", "b1 b2")]
    [Arguments("child::{'b', 'e'}", "b1 b2 e")]
    [Arguments("child::{'e', 'b'}", "b1 b2 e")]
    [Arguments("child::{()}", "()")]
    [Arguments("child::{1}", "()")]
    [Arguments("child::{'not a name', 5}", "()")]
    [Arguments("child::{'b'}[2]", "b2")]
    [Arguments("child::{'b', 'e'}[last()]", "e")]
    [Arguments("child::{ xs:QName('b') }", "b1 b2")]
    [Arguments("child::{ ['b', 'e'] }", "b1 b2 e")]
    [Arguments("child::{ QName('urn:p', 'p:e') }", "e")]
    [Arguments("child::{ QName('urn:q', 'e') }", "()")]
    [Arguments("child::{ QName('', 'b') }", "b1 b2")]
    [Arguments("child::{ xs:untypedAtomic('b') }", "b1 b2")]
    [Arguments("child::{ xs:anyURI('b') }", "b1 b2")]
    [Arguments("child::{ concat('b', '') }", "b1 b2")]
    [Arguments("child::{'b'} | child::p:e", "b1 b2 e")]
    [Arguments("child::{}", "()")]
    [Arguments("child::{'b'}[1]", "b1")]
    [Arguments("child::(b|p:e)[1]", "b1")]
    [Arguments("child::(b|p:e)[position() le 2][last()]", "b2")]
    [Arguments("child::(element(b, xs:untyped)|text())", "b1 b2")]
    [Arguments("child::(element(b)|element(p:e))", "b1 b2 e")]
    [Arguments("descendant::(element(i, xs:untyped)|comment())", "c i")]
    [Arguments("namespace::{'p'}", "ns")]
    [Arguments("namespace::(p|xml)", "ns")]
    [Arguments("descendant::{'i'}", "i")]
    [Arguments(".//child::{'b'}[1]", "b1")]
    [Arguments("*/child::{'i'}", "i")]
    public async Task Evaluate_ADynamicNodeTest_SelectsTheNodesWhoseNameEqualsAnItem(
        string expression,
        string expected
    ) => await Assert.That(Run(expression, "a")).IsEqualTo(expected);

    [Test]
    [Arguments("for $n in ('b', 'e') return child::{$n}", "b1 b2 e")]
    [Arguments("let $n := 'e' return child::{$n}", "e")]
    [Arguments("let $n := 'b' return child::{$n}[1]", "b1")]
    [Arguments("let $n := ('i', 'b') return descendant::{$n}", "b1 b2 i")]
    [Arguments("let $n := 'b' return (function($c) { $c/child::{$n} })(.)", "b1 b2")]
    [Arguments("let $f := function($n) { child::{$n} } return $f('b')", "XPDY0002")]
    [Arguments("(for $n in ('b', 'zz') return child::{$n}) => count()", "integer:2")]
    public async Task Evaluate_ADynamicNodeTest_ReadsTheVariablesInScope(string expression, string expected) =>
        await Assert.That(Outcome(expression, "a")).IsEqualTo(expected);

    [Test]
    [Arguments("child::{ . }")]
    [Arguments("child::{ name() }")]
    [Arguments("child::{ position() }")]
    [Arguments("child::{ last() }")]
    [Arguments("child::{ local-name(.) }")]
    [Arguments("@{ name(.) }")]
    public async Task Evaluate_ADynamicNodeTestThatDependsOnTheFocus_RaisesXPDY0002(string expression) =>
        await Assert.That(Outcome(expression, "a")).IsEqualTo("XPDY0002");

    [Test]
    [Arguments("child::{ function() { 1 } }")]
    [Arguments("child::{ map { 'b': 1 } }")]
    [Arguments("child::{ ('b', fn { 1 }) }")]
    public async Task Evaluate_ADynamicNodeTestWithAnItemThatHasNoAtomicValue_RaisesFOTY0013(string expression) =>
        await Assert.That(Outcome(expression, "a")).IsEqualTo("FOTY0013");

    [Test]
    [Arguments("child::{ 'b' } and true()", "boolean:True")]
    [Arguments("child::(b|p:e) and true()", "boolean:True")]
    [Arguments("child::(zz|yy) or false()", "boolean:False")]
    [Arguments("count(child::{ 'b' })", "integer:2")]
    [Arguments("count(child::(b|p:e))", "integer:3")]
    [Arguments("exists(child::(zz|yy))", "boolean:False")]
    [Arguments("empty(child::{'zz'})", "boolean:True")]
    public async Task Evaluate_TheForms_AsOperandsAndArguments_Work(string expression, string expected) =>
        await Assert.That(Outcome(expression, "a")).IsEqualTo(expected);

    [Test]
    [Arguments("child::(b|c)")]
    [Arguments("@{'id'}")]
    [Arguments("child::{'b'}")]
    public async Task Compile_TheForms_InVersion31_FailsWithXPST0003(string expression) =>
        await Assert.That(Outcome(expression, "a", XPathVersion.V31)).IsEqualTo("XPST0003");

    [Test]
    [Arguments("child::(b|c)", "child", "element(*)")]
    [Arguments("@(b|c)", "attribute", "attribute(*)")]
    [Arguments("child::(b|text())", "child", "node()")]
    [Arguments("child::{'b'}", "child", "element(*)")]
    [Arguments("@{'b'}", "attribute", "attribute(*)")]
    public async Task NodeTestItem_OfTheForms_CoversEveryOperand(string text, string axisName, string expected)
    {
        _ = XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out var syntax, out _);
        var step = (AxisStep)syntax!;
        var axis = Enum.Parse<Axis>(axisName, ignoreCase: true);

        var item = StaticTypeEnvironment.Create(XPathStaticContext.Default).NodeTestItem(axis, step.Test);

        await Assert.That(item.ToString()).IsEqualTo(expected);
    }

    private static string Run(string expression, string context) =>
        PathFixture.Render(Evaluate(expression, context, XPathVersion.V40));

    private static string Outcome(string expression, string context, XPathVersion version = XPathVersion.V40)
    {
        try
        {
            var result = Evaluate(expression, context, version);
            return result.Count > 0 && result[0].TryGetNode(out _)
                ? PathFixture.Render(result)
                : ArithmeticFixture.Describe(result);
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static XdmSequence Evaluate(string expression, string context, XPathVersion version)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var diagnostic))
        {
            throw new XPathException(diagnostic);
        }

        var statics = PathFixture.Statics.ToBuilder().WithVersion(version).Build();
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
            throw new XPathException(diagnostic);
        }

        using var evaluation = PathFixture.NewContext();
        evaluation.SetContextItem(XdmItem.FromNode(PathFixture.Node(context)));
        return compiled!.Evaluate(evaluation);
    }
}
