namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The XPath 4.0 name test union <c>NameTest ("|" NameTest)*</c> in <c>element()</c>, <c>attribute()</c>, and <c>document-node(element())</c>.
/// The tree is the one of <see cref="PathFixture"/>: document order <c>doc a id lang b1 t1 c pi b2 t2 i x t3 e</c>, with the children
/// <c>b1 c pi b2 e</c> below <c>a</c>; <c>id</c> and <c>lang</c> are attributes of <c>a</c>, <c>lang</c> and <c>e</c> are in the
/// namespace of the prefix <c>p</c>.
/// </summary>
public class XPath40NameTestUnionTests
{
    [Test]
    [Arguments(
        "self::element(a|b)",
        "ElementTest<IsNillable=False>(NameTest<Kind=QualifiedName,LocalName=a> NameTest<Kind=QualifiedName,LocalName=b>)"
    )]
    [Arguments("self::element(a|b|p:c)", "ElementTest<IsNillable=False>(NameTest<Kind=QualifiedName,LocalName=a>")]
    [Arguments(
        "self::attribute(a|b)",
        "AttributeTest(NameTest<Kind=QualifiedName,LocalName=a> NameTest<Kind=QualifiedName,LocalName=b>)"
    )]
    [Arguments(
        "self::document-node(element(a|b))",
        "DocumentTest(ElementTest<IsNillable=False>(NameTest<Kind=QualifiedName,LocalName=a> NameTest<Kind=QualifiedName,LocalName=b>))"
    )]
    [Arguments(
        "self::element(*|a)",
        "ElementTest<IsNillable=False>(NameTest<Kind=AnyName> NameTest<Kind=QualifiedName,LocalName=a>)"
    )]
    [Arguments("self::element(p:*|*:a)", "ElementTest<IsNillable=False>(NameTest<Kind=AnyLocalName")]
    [Arguments(
        "self::element(a|b, xs:string)",
        "ElementTest<IsNillable=False>(NameTest<Kind=QualifiedName,LocalName=a>"
    )]
    public async Task Parse_ANameTestUnion_InVersion40_YieldsAKindTest(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).Contains(expected);

    [Test]
    [Arguments("self::element(a|b)")]
    [Arguments("self::attribute(a|b)")]
    [Arguments("self::document-node(element(a|b))")]
    [Arguments("self::document-node(a)")]
    [Arguments("self::document-node(*)")]
    [Arguments("self::document-node(a|b)")]
    [Arguments("self::element(*:a)")]
    [Arguments("self::element(p:*)")]
    [Arguments("self::attribute(p:*)")]
    public async Task Parse_ANameTestUnion_InVersion31_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V31).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("self::element(a|)")]
    [Arguments("self::element(|a)")]
    [Arguments("self::element(a||b)")]
    [Arguments("self::element(a|text())")]
    [Arguments("self::element((a|b))")]
    [Arguments("self::schema-element(a|b)")]
    [Arguments("self::document-node(a|)")]
    [Arguments("self::document-node(text())")]
    [Arguments("self::document-node(a, b)")]
    public async Task Parse_AnInvalidNameTestUnion_InVersion40_FailsWithXPST0003(string text) =>
        await Assert.That(Diagnose(text, XPathVersion.V40).QName).IsEqualTo(XPathErrorCodes.XPST0003);

    [Test]
    [Arguments("document-node(a)", "document-node(element(a))")]
    [Arguments("document-node(*)", "document-node(element(*))")]
    [Arguments("document-node(a|b)", "document-node(element(a|b))")]
    [Arguments("document-node(p:*|*:a)", "document-node(element(p:*|*:a))")]
    public async Task Parse_ABareNameTestInDocumentNode_InVersion40_EqualsTheElementForm(string bare, string wrapped) =>
        await Assert
            .That(Tree($"self::{bare}", XPathVersion.V40))
            .IsEqualTo(Tree($"self::{wrapped}", XPathVersion.V40));

    [Test]
    [Arguments("self::document-node(a)", "doc", "doc")]
    [Arguments("self::document-node(*)", "doc", "doc")]
    [Arguments("self::document-node(a|b)", "doc", "doc")]
    [Arguments("self::document-node(b|c)", "doc", "()")]
    [Arguments("self::document-node(b)", "doc", "()")]
    [Arguments("self::document-node(*:a|zz)", "doc", "doc")]
    [Arguments("self::document-node(p:*|zz)", "doc", "()")]
    [Arguments("self::document-node(a|b)", "a", "()")]
    public async Task Evaluate_ABareNameTestInDocumentNode_RequiresTheDocumentElementToMatch(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("self::document-node(a)", "doc")]
    [Arguments("self::document-node(a|b)", "doc")]
    public async Task Evaluate_ABareNameTestInDocumentNode_InVersion31_FailsWithXPST0003(
        string expression,
        string context
    ) => await Assert.That(Outcome(expression, context, XPathVersion.V31)).IsEqualTo("XPST0003");

    [Test]
    [Arguments("element(a)")]
    [Arguments("element(*)")]
    [Arguments("element(a, xs:string?)")]
    [Arguments("attribute(a)")]
    [Arguments("document-node(element(a))")]
    public async Task Parse_ASingleName_KeepsTheTreeOfVersion31(string text) =>
        await Assert.That(Tree($"self::{text}", XPathVersion.V40)).IsEqualTo(Tree($"self::{text}", XPathVersion.V31));

    [Test]
    [Arguments("child::element(b|p:e)", "b1 b2 e")]
    [Arguments("child::element(b|c)", "b1 b2")]
    [Arguments("child::element(b)", "b1 b2")]
    [Arguments("child::element(zz|yy)", "()")]
    [Arguments("child::element(b|p:e)[2]", "b2")]
    [Arguments("child::element(b|p:e)[last()]", "e")]
    [Arguments("child::element(b|b)", "b1 b2")]
    public async Task Evaluate_AnElementUnion_SelectsTheElementsOfAnyName(string expression, string expected) =>
        await Assert.That(Run(expression, "a")).IsEqualTo(expected);

    [Test]
    [Arguments("child::element(*|b)", "b1 b2 e")]
    [Arguments("child::element(b|p:*)", "b1 b2 e")]
    [Arguments("child::element(c|p:*)", "e")]
    [Arguments("child::element(*:e|*:b)", "b1 b2 e")]
    [Arguments("child::element(*:e|zz)", "e")]
    [Arguments("child::element(Q{http://example.invalid/none}*|b)", "b1 b2")]
    [Arguments("child::element(*:zz)", "()")]
    public async Task Evaluate_AnElementUnionWithWildcards_MatchesTheWildcardMembers(
        string expression,
        string expected
    ) => await Assert.That(Run(expression, "a")).IsEqualTo(expected);

    [Test]
    [Arguments("child::element(b|p:e)", "a", "b1 b2 e")]
    [Arguments("self::element(a|b)", "a", "a")]
    [Arguments("self::element(b|c)", "a", "()")]
    [Arguments("self::element(a|b)", "id", "()")]
    [Arguments("self::element(a|b)", "t1", "()")]
    [Arguments("child::element(b|i)", "b2", "i")]
    [Arguments("descendant::element(b|i)[1]", "a", "b1")]
    [Arguments("ancestor::element(a|b)[1]", "t1", "b1")]
    public async Task Evaluate_AnElementUnionInAStep_OnlyAcceptsElements(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("attribute::attribute(id|p:lang)", "a", "id lang")]
    [Arguments("@attribute(id|p:lang)", "a", "id lang")]
    [Arguments("@attribute(id|zz)", "a", "id")]
    [Arguments("@attribute(*|zz)", "a", "id lang")]
    [Arguments("@attribute(p:*|zz)", "a", "lang")]
    [Arguments("@attribute(*:lang|zz)", "a", "lang")]
    [Arguments("@attribute(id|p:lang)", "b1", "()")]
    [Arguments("self::attribute(id|p:lang)", "id", "id")]
    [Arguments("self::attribute(id|p:lang)", "a", "()")]
    [Arguments("child::attribute(id|p:lang)", "a", "()")]
    public async Task Evaluate_AnAttributeUnion_SelectsTheAttributesOfAnyName(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("self::document-node(element(a))", "doc", "doc")]
    [Arguments("self::document-node(element(a|b))", "doc", "doc")]
    [Arguments("self::document-node(element(b|a))", "doc", "doc")]
    [Arguments("self::document-node(element(b|c))", "doc", "()")]
    [Arguments("self::document-node(element(*|b))", "doc", "doc")]
    [Arguments("self::document-node(element(b|*:a))", "doc", "doc")]
    [Arguments("self::document-node(element(b|p:*))", "doc", "()")]
    [Arguments("self::document-node(element(a|b))", "a", "()")]
    public async Task Evaluate_ADocumentNodeUnion_RequiresTheDocumentElementToMatchAnyName(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context)).IsEqualTo(expected);

    [Test]
    [Arguments("self::element(a)", "a", "a")]
    [Arguments("self::element(*)", "a", "a")]
    [Arguments("self::element(b)", "a", "()")]
    [Arguments("@attribute(id)", "a", "id")]
    [Arguments("self::document-node(element(a))", "doc", "doc")]
    public async Task Evaluate_ThePlainForm_InVersion31_IsUnchanged(
        string expression,
        string context,
        string expected
    ) => await Assert.That(Run(expression, context, XPathVersion.V31)).IsEqualTo(expected);

    [Test]
    [Arguments("self::element(a|b)", "a")]
    [Arguments("@attribute(id|p:lang)", "a")]
    [Arguments("self::document-node(element(a|b))", "doc")]
    public async Task Evaluate_AUnion_InVersion31_FailsWithXPST0003(string expression, string context) =>
        await Assert.That(Outcome(expression, context, XPathVersion.V31)).IsEqualTo("XPST0003");

    [Test]
    public async Task Evaluate_AUnionWithAnUnboundPrefix_FailsWithXPST0081() =>
        await Assert.That(Outcome("child::element(b|zz:c)", "a")).IsEqualTo("XPST0081");

    private static string Run(string expression, string context, XPathVersion version = XPathVersion.V40) =>
        PathFixture.Render(Evaluate(expression, context, version));

    private static string Outcome(string expression, string context, XPathVersion version = XPathVersion.V40)
    {
        try
        {
            return PathFixture.Render(Evaluate(expression, context, version));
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
