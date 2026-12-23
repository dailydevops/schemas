namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The XPath 4.0 axes <c>following-or-self</c>, <c>following-sibling-or-self</c>, <c>preceding-or-self</c>,
/// <c>preceding-sibling-or-self</c>, and <c>item</c>. The tree is the one of <see cref="PathFixture"/>: document order
/// <c>doc a id lang b1 t1 c pi b2 t2 i x t3 e</c>, with the children <c>b1 c pi b2 e</c> below <c>a</c>.
/// </summary>
public class XPath40OrSelfAxesTests
{
    [Test]
    [Arguments("following-or-self::node()", "FollowingOrSelf")]
    [Arguments("following-sibling-or-self::b", "FollowingSiblingOrSelf")]
    [Arguments("preceding-or-self::*", "PrecedingOrSelf")]
    [Arguments("preceding-sibling-or-self::text()", "PrecedingSiblingOrSelf")]
    [Arguments("item::node()", "Item")]
    public async Task Parse_TheAxis_InVersion40_YieldsAnAxisStep(string text, string axis) =>
        await Assert.That(Tree(text, XPathVersion.V40)).Contains($"AxisStep<Axis={axis}");

    [Test]
    [Arguments("following-or-self::node()")]
    [Arguments("following-sibling-or-self::node()")]
    [Arguments("preceding-or-self::node()")]
    [Arguments("preceding-sibling-or-self::node()")]
    [Arguments("item::node()")]
    public async Task Parse_TheAxis_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("following-or-self")]
    [Arguments("following-sibling-or-self/preceding-or-self")]
    [Arguments("preceding-sibling-or-self[item]")]
    [Arguments("a/item")]
    public async Task Parse_TheAxisNameOutsideAxisPosition_IsAnElementNameInBothVersions(string text)
    {
        await Assert.That(Tree(text, XPathVersion.V31)).DoesNotContain("ERROR");
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(Tree(text, XPathVersion.V31));
    }

    [Test]
    [Arguments("following-sibling-or-self::node()", "b1", "b1 c pi b2 e")]
    [Arguments("following-sibling-or-self::node()", "b2", "b2 e")]
    [Arguments("following-sibling-or-self::node()", "e", "e")]
    [Arguments("following-sibling-or-self::b", "b1", "b1 b2")]
    [Arguments("following-sibling-or-self::node()", "a", "a")]
    [Arguments("following-sibling-or-self::node()", "id", "id")]
    [Arguments("following-sibling-or-self::node()[2]", "b1", "c")]
    public async Task Evaluate_FollowingSiblingOrSelf_ReturnsTheOriginAndItsFollowingSiblings(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("preceding-sibling-or-self::node()", "b2", "b1 c pi b2")]
    [Arguments("preceding-sibling-or-self::node()", "b1", "b1")]
    [Arguments("preceding-sibling-or-self::node()", "a", "a")]
    [Arguments("preceding-sibling-or-self::node()", "id", "id")]
    [Arguments("preceding-sibling-or-self::node()[1]", "b2", "b2")]
    [Arguments("preceding-sibling-or-self::node()[2]", "b2", "pi")]
    [Arguments("preceding-sibling-or-self::b", "e", "b1 b2")]
    public async Task Evaluate_PrecedingSiblingOrSelf_ReturnsTheOriginAndItsPrecedingSiblingsNearestFirst(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("following-or-self::node()", "b2", "b2 e")]
    [Arguments("following-or-self::node()", "e", "e")]
    [Arguments("following-or-self::node()", "i", "i t3 e")]
    [Arguments("following-or-self::*", "b1", "b1 b2 i e")]
    [Arguments("following-or-self::node()[1]", "b2", "b2")]
    [Arguments("following-or-self::node()[2]", "b2", "e")]
    public async Task Evaluate_FollowingOrSelf_ReturnsTheOriginAndTheFollowingAxisInDocumentOrder(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("preceding-or-self::node()", "c", "b1 t1 c")]
    [Arguments("preceding-or-self::node()", "b1", "b1")]
    [Arguments("preceding-or-self::node()", "x", "b1 t1 c pi t2 x")]
    [Arguments("preceding-or-self::node()[1]", "c", "c")]
    [Arguments("preceding-or-self::node()[2]", "c", "t1")]
    [Arguments("preceding-or-self::*", "pi", "b1")]
    public async Task Evaluate_PrecedingOrSelf_ReturnsTheOriginAndThePrecedingAxisWithoutAncestors(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("*/following-sibling-or-self::node()", "a", "b1 c pi b2 e")]
    [Arguments("*/preceding-sibling-or-self::node()", "a", "b1 c pi b2 e")]
    [Arguments("b/following-or-self::node()", "a", "b1 c pi b2 t2 i x t3 e")]
    public async Task Evaluate_TheAxisOverSeveralContextNodes_IsInDocumentOrderWithoutDuplicates(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    public async Task Evaluate_ItemAxisOnAnXNode_RaisesXPTY0004()
    {
        var exception = Raised("item::node()", "a");

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
    }

    private static string Run(string expression, string context) => PathFixture.Render(Evaluate(expression, context));

    private static XPathException? Raised(string expression, string context) =>
        ArithmeticFixture.Raised(() => Evaluate(expression, context));

    private static XdmSequence Evaluate(string expression, string context)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic);
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                PathFixture.Statics,
                PathFixture.Registry(),
                out var compiled,
                out diagnostic
            )
        )
        {
            throw new InvalidOperationException(diagnostic.Code);
        }

        using var evaluation = PathFixture.NewContext();
        evaluation.SetContextItem(XdmItem.FromNode(PathFixture.Node(context)));
        return compiled!.Evaluate(evaluation);
    }
}
