namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Axes;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using static AxisFixture;

public class NodeTestTests
{
    // Name tests: QName, *, prefix:*, *:local; the principal node kind of the axis is respected.
    [Test]
    [Arguments("child::b", "a", "b b")]
    [Arguments("child::p:e", "a", "p:e")]
    [Arguments("child::e", "a", "")]
    [Arguments("child::zzz", "a", "")]
    [Arguments("child::*", "a", "b b p:e")]
    [Arguments("child::*", "doc", "a")]
    [Arguments("child::p:*", "a", "p:e")]
    [Arguments("child::*:b", "a", "b b")]
    [Arguments("child::*:e", "a", "p:e")]
    [Arguments("child::*:zzz", "a", "")]
    [Arguments("child::id", "a", "")]
    [Arguments("descendant::*", "doc", "a b b i p:e")]
    [Arguments("descendant-or-self::*", "a", "a b b i p:e")]
    [Arguments("self::*", "id", "")]
    [Arguments("self::id", "id", "")]
    [Arguments("self::a", "a", "a")]
    [Arguments("attribute::*", "a", "@id @p:lang")]
    [Arguments("attribute::id", "a", "@id")]
    [Arguments("attribute::lang", "a", "")]
    [Arguments("attribute::p:lang", "a", "@p:lang")]
    [Arguments("attribute::p:*", "a", "@p:lang")]
    [Arguments("attribute::*:id", "a", "@id")]
    [Arguments("attribute::*:lang", "a", "@p:lang")]
    [Arguments("attribute::b", "a", "")]
    [Arguments("@id", "a", "@id")]
    public async Task Walk_NameTest_MatchesOnInternedNamesAndPrincipalKind(
        string step,
        string context,
        string expected
    ) => await Assert.That(Eval(step, context)).IsEqualTo(expected);

    // XPath 3.0/3.1: a Q{uri}local name test matches on the URI of the braces, not on a prefix or the default namespace.
    [Test]
    [Arguments("child::Q{urn:p}e", "a", "p:e")]
    [Arguments("child::Q{ urn:p }e", "a", "p:e")]
    [Arguments("child::Q{urn:other}e", "a", "")]
    [Arguments("child::Q{}b", "a", "b b")]
    [Arguments("attribute::Q{urn:p}lang", "a", "@p:lang")]
    public async Task Walk_BracedNameTest_MatchesOnTheBracedUri(string step, string context, string expected)
    {
        _ = XPathParser.TryParse(step, XPathVersion.V30, out var expression, out _);
        var parsed = (AxisStep)expression!;
        _ = XPathNodeTest.TryFromSyntax(parsed.Test, parsed.Axis, Statics, out var test);
        var contextNode = Node(context);
        var iterator = new XPathAxisIterator(contextNode, parsed.Axis, test.Bind(contextNode.Tree!.Names));
        var names = new List<string>();
        while (iterator.MoveNext())
        {
            names.Add(Label(iterator.Current));
        }

        await Assert.That(string.Join(' ', names)).IsEqualTo(expected);
    }

    [Test]
    public async Task Walk_DefaultElementNamespace_AppliesToElementNamesOnly()
    {
        var statics = Statics.ToBuilder().WithDefaultElementNamespace("urn:p").Build();

        await Assert.That(Eval("child::e", "a", statics)).IsEqualTo("p:e");
        await Assert.That(Eval("child::b", "a", statics)).IsEqualTo("");
        await Assert.That(Eval("attribute::id", "a", statics)).IsEqualTo("@id");
    }

    // The wildcard element namespace (xpath-default-namespace="##any" of XSLT 4.0): an unprefixed element name matches in every namespace, a prefixed one
    // and an attribute name do not change.
    [Test]
    public async Task Walk_AnyElementNamespace_MatchesUnprefixedElementNamesInEveryNamespace()
    {
        var statics = Statics.ToBuilder().WithAnyElementNamespace().Build();

        await Assert.That(Eval("child::e", "a", statics)).IsEqualTo("p:e");
        await Assert.That(Eval("child::b", "a", statics)).IsEqualTo("b b");
        await Assert.That(Eval("child::p:e", "a", statics)).IsEqualTo("p:e");
        await Assert.That(Eval("attribute::id", "a", statics)).IsEqualTo("@id");
        await Assert.That(Eval("attribute::lang", "a", statics)).IsEqualTo("");
    }

    [Test]
    public async Task Walk_DefaultElementNamespaceAfterTheWildcard_ReplacesIt()
    {
        var statics = Statics.ToBuilder().WithAnyElementNamespace().WithDefaultElementNamespace("urn:p").Build();

        await Assert.That(statics.AnyElementNamespace).IsFalse();
        await Assert.That(Eval("child::b", "a", statics)).IsEqualTo("");
        await Assert.That(Eval("child::e", "a", statics)).IsEqualTo("p:e");
    }

    [Test]
    [Arguments("child::text()", "b2", "'t2' 't3'")]
    [Arguments("child::text()", "a", "")]
    [Arguments("self::text()", "t1", "'t1'")]
    [Arguments("descendant::text()", "a", "'t1' 't2' 'x' 't3'")]
    [Arguments("attribute::text()", "a", "")]
    [Arguments("child::comment()", "a", "#c")]
    [Arguments("self::comment()", "c", "#c")]
    [Arguments("child::comment()", "b1", "")]
    [Arguments("child::processing-instruction()", "a", "?pi")]
    [Arguments("child::processing-instruction(pi)", "a", "?pi")]
    [Arguments("child::processing-instruction('pi')", "a", "?pi")]
    [Arguments("child::processing-instruction(other)", "a", "")]
    [Arguments("child::node()", "a", "b #c ?pi b p:e")]
    [Arguments("attribute::node()", "a", "@id @p:lang")]
    [Arguments("child::element()", "a", "b b p:e")]
    [Arguments("child::element(*)", "a", "b b p:e")]
    [Arguments("child::element(b)", "a", "b b")]
    [Arguments("child::element(p:e)", "a", "p:e")]
    [Arguments("child::element(e)", "a", "")]
    [Arguments("self::element(a)", "a", "a")]
    [Arguments("child::attribute()", "a", "")]
    [Arguments("attribute::attribute()", "a", "@id @p:lang")]
    [Arguments("attribute::attribute(*)", "a", "@id @p:lang")]
    [Arguments("attribute::attribute(id)", "a", "@id")]
    [Arguments("attribute::attribute(p:lang)", "a", "@p:lang")]
    [Arguments("attribute::attribute(lang)", "a", "")]
    [Arguments("self::attribute(id)", "id", "@id")]
    [Arguments("self::element()", "id", "")]
    [Arguments("self::document-node()", "doc", "/")]
    [Arguments("self::document-node()", "a", "")]
    [Arguments("self::document-node(element(a))", "doc", "/")]
    [Arguments("self::document-node(element(*))", "doc", "/")]
    [Arguments("self::document-node(element(b))", "doc", "")]
    [Arguments("self::document-node(element(a))", "a", "")]
    public async Task Walk_KindTest_MatchesTheNodeKind(string step, string context, string expected) =>
        await Assert.That(Eval(step, context)).IsEqualTo(expected);

    [Test]
    [Arguments("child::schema-element(a)")]
    [Arguments("child::schema-attribute(id)")]
    [Arguments("child::element(a, xs:string)")]
    [Arguments("child::attribute(id, xs:string)")]
    [Arguments("self::document-node(schema-element(a))")]
    public async Task TryFromSyntax_TestOutsideTheScope_ReturnsFalse(string step)
    {
        var parsed = Parse(step);

        var supported = XPathNodeTest.TryFromSyntax(parsed.Test, parsed.Axis, Statics, out _);

        await Assert.That(supported).IsFalse();
    }

    // XPath 3.0, 2: a URIQualifiedName in the reserved xmlns namespace is a static error in a name test.
    [Test]
    [Arguments("child::Q{http://www.w3.org/2000/xmlns/}local")]
    [Arguments("attribute::Q{http://www.w3.org/2000/xmlns/}local")]
    [Arguments("child::Q{ http://www.w3.org/2000/xmlns/ }local")]
    public async Task TryFromSyntax_ReservedXmlnsNamespace_YieldsXQST0070(string step)
    {
        _ = XPathParser.TryParse(step, XPathVersion.V30, out var expression, out _);
        var parsed = (AxisStep)expression!;

        var failure = Assert.Throws<XPathException>(() =>
            XPathNodeTest.TryFromSyntax(parsed.Test, parsed.Axis, Statics, out _)
        );

        await Assert.That(failure.Diagnostic.QName).IsEqualTo(XPathErrorCodes.XQST0070);
    }

    [Test]
    public async Task TryFromSyntax_UnboundPrefix_YieldsXPST0081()
    {
        var parsed = Parse("child::q:x");

        var failure = Assert.Throws<XPathException>(() =>
            XPathNodeTest.TryFromSyntax(parsed.Test, parsed.Axis, Statics, out _)
        );

        await Assert.That(failure.Diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0081);
    }

    // The static error carries the location of the node test, like the other static errors of the compile pipeline.
    [Test]
    [Arguments((int)NameTestKind.QualifiedName, "q", "x", (int)Axis.Child)]
    [Arguments((int)NameTestKind.QualifiedName, "q", "x", (int)Axis.Attribute)]
    [Arguments((int)NameTestKind.AnyLocalName, "q", null, (int)Axis.Child)]
    public async Task TryFromSyntax_UnboundPrefixInNameTest_ReportsTheLocationOfTheTest(
        int kind,
        string prefix,
        string? localName,
        int axis
    )
    {
        var test = new NameTest(new SourceSpan(2, 3), (NameTestKind)kind, prefix, localName);

        var failure = Assert.Throws<XPathException>(() =>
            XPathNodeTest.TryFromSyntax(test, (Axis)axis, Statics, out _)
        );

        await Assert.That(failure.Diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0081);
        await Assert.That(failure.Diagnostic.Offset).IsEqualTo(2);
        await Assert.That(failure.Diagnostic.Length).IsEqualTo(3);
    }

    [Test]
    [Arguments("child::element(q:x)", 7, 12)]
    [Arguments("attribute::attribute(q:x)", 11, 14)]
    [Arguments("self::document-node(element(q:x))", 6, 27)]
    public async Task TryFromSyntax_UnboundPrefixInKindTest_ReportsTheLocationOfTheTest(
        string step,
        int offset,
        int length
    )
    {
        var parsed = Parse(step);

        var failure = Assert.Throws<XPathException>(() =>
            XPathNodeTest.TryFromSyntax(parsed.Test, parsed.Axis, Statics, out _)
        );

        await Assert.That(failure.Diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0081);
        await Assert.That(failure.Diagnostic.Offset).IsEqualTo(offset);
        await Assert.That(failure.Diagnostic.Length).IsEqualTo(length);
    }
}
