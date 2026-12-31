namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Axes;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The namespace nodes of XPath 4.0 (XPath and XQuery Functions and Operators 4.0, qt4cg/qtspecs commit
/// f0c99407a0db5b0f23fe892f2c6a66602aaece49): the implicit <c>xml</c> namespace node is in scope of every element, and the namespace
/// nodes of two elements are distinct nodes even where the elements share their bindings. XPath 3.1 and lower are unchanged.
/// </summary>
public class NamespaceNodeTests
{
    // a: p, xml. b: p, q, xml. c: p, q, xml. d: p (urn:p2), xml.
    private const string Doc =
        "let $d := parse-xml('<a xmlns:p=\"urn:p\"><b xmlns:q=\"urn:q\"><c/></b><d xmlns:p=\"urn:p2\"/></a>') return ";

    // e: the default namespace, p, xml. f undeclares the default namespace: p, xml.
    private const string Default =
        "let $d := parse-xml('<e xmlns=\"urn:e\" xmlns:p=\"urn:p\"><f xmlns=\"\"/></e>') return ";

    private static string Show(string expression, XPathVersion version)
    {
        var compiled = ArrayFixture.TryCompile(expression, version, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    [Test]
    [Arguments("count($d//*/namespace::*)", "10")]
    [Arguments("count($d/a/namespace::*)", "2")]
    [Arguments("count($d//c/namespace::*)", "3")]
    [Arguments("count($d//d/namespace::*)", "2")]
    [Arguments("count($d/a/namespace-node())", "2")]
    [Arguments("count($d//c/namespace::namespace-node())", "3")]
    [Arguments("count($d//c/namespace::xml)", "1")]
    [Arguments("count($d//c/namespace::*[self::namespace-node()])", "3")]
    [Arguments("string($d//c/namespace::xml)", "http://www.w3.org/XML/1998/namespace")]
    [Arguments("$d//c/namespace::xml/name()", "xml")]
    [Arguments("$d//c/namespace::xml/local-name()", "xml")]
    [Arguments("string-join(sort($d//c/namespace::*/name()), ',')", "p,q,xml")]
    [Arguments("string-join(sort($d//d/namespace::*/string()), ',')", "http://www.w3.org/XML/1998/namespace,urn:p2")]
    public async Task Evaluate_NamespaceAxis_ReturnsTheImplicitXmlNodeUnderXPath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(Doc + expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("count($d//*/namespace::*)")]
    [Arguments("count($d//c/namespace::*)")]
    [Arguments("count($d/a/namespace-node())")]
    [Arguments("count($d//c/namespace::xml)")]
    [Arguments("string-join(sort($d//c/namespace::*/name()), ',')")]
    public async Task Evaluate_NamespaceAxis_DeliversNoXmlNodeBelowXPath40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The 3.1 results are pinned as they are today: no xml node, and the rows that c shares with b are delivered once for each element.
        var expected = expression switch
        {
            "count($d//*/namespace::*)" => "6",
            "count($d//c/namespace::*)" => "2",
            "count($d/a/namespace-node())" => "1",
            "count($d//c/namespace::xml)" => "0",
            _ => "p,q",
        };
        await Assert.That(Show(Doc + expression, XPathVersion.V31)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("$d//b/namespace::q is $d//c/namespace::q", "false")]
    [Arguments("let $b := $d//b return $b/namespace::q is $b/namespace::q", "true")]
    [Arguments("$d//b/namespace::xml is $d//c/namespace::xml", "false")]
    [Arguments("let $c := $d//c return $c/namespace::xml is $c/namespace::xml", "true")]
    [Arguments("count($d//b/namespace::q | $d//c/namespace::q)", "2")]
    [Arguments("count($d//c/namespace::q | $d//c/namespace::q)", "1")]
    [Arguments("count($d//b/namespace::q intersect $d//c/namespace::q)", "0")]
    [Arguments("count($d//b/namespace::q except $d//c/namespace::q)", "1")]
    [Arguments("count(($d//b/namespace::q, $d//c/namespace::q)/..)", "2")]
    public async Task Evaluate_NamespaceNodes_AreDistinctPerElementUnderXPath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(Doc + expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("$d//c/namespace::q/../name()", "c")]
    [Arguments("$d//c/namespace::xml/../name()", "c")]
    [Arguments("$d//c/namespace::q/parent::*/name()", "c")]
    [Arguments("$d//c/namespace::q/ancestor::*/name() => string-join(',')", "a,b,c")]
    [Arguments("$d//c/namespace::xml/ancestor::*/name() => string-join(',')", "a,b,c")]
    [Arguments("count($d//c/namespace::q/following::*)", "1")]
    [Arguments("count($d//d/namespace::xml/preceding::*)", "2")]
    [Arguments("count($d//c/namespace::q/following-sibling::node())", "0")]
    [Arguments("count($d//c/namespace::q/preceding-sibling::node())", "0")]
    [Arguments("root($d//c/namespace::xml) is $d", "true")]
    public async Task Evaluate_NavigationFromNamespaceNodes_StartsAtTheElementItWasReachedFrom(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(Doc + expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("$d//c/namespace::xml << $d//c/namespace::q", "false")]
    [Arguments("$d//c/namespace::q << $d//c/namespace::xml", "true")]
    [Arguments("$d//c << $d//c/namespace::q", "true")]
    [Arguments("$d//b/namespace::xml << $d//b/node()", "true")]
    [Arguments("$d//b/namespace::xml << $d//c", "true")]
    [Arguments("$d//c << $d//b/namespace::xml", "false")]
    [Arguments("$d//b/namespace::q << $d//c/namespace::q", "true")]
    [Arguments("$d//c/namespace::q >> $d//b/namespace::xml", "true")]
    [Arguments("string-join(for $n in $d//*/namespace::* return $n/../name(), ',')", "a,a,b,b,b,c,c,c,d,d")]
    public async Task Evaluate_DocumentOrder_PlacesNamespaceNodesAfterTheirElement(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(Doc + expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("path($d//c/namespace::xml)", "/Q{}a[1]/Q{}b[1]/Q{}c[1]/namespace::xml")]
    [Arguments("path($d//c/namespace::q)", "/Q{}a[1]/Q{}b[1]/Q{}c[1]/namespace::q")]
    [Arguments("path($d//b/namespace::q)", "/Q{}a[1]/Q{}b[1]/namespace::q")]
    [Arguments("string(siblings($d//c/namespace::xml))", "http://www.w3.org/XML/1998/namespace")]
    [Arguments("count(siblings($d//c/namespace::xml))", "1")]
    [Arguments("count(innermost($d//*/namespace::*))", "10")]
    [Arguments("count(outermost($d//*/namespace::*))", "10")]
    [Arguments("count(innermost(($d//b/namespace::q, $d//c/namespace::q)))", "2")]
    public async Task Evaluate_FunctionsOverNamespaceNodes_UseTheOwnerElement(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(Doc + expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("count($d/*/namespace::*)", "3")]
    [Arguments("count($d/*/*/namespace::*)", "2")]
    [Arguments("count($d/*/*/namespace::xml)", "1")]
    [Arguments("string-join(sort($d/*/namespace::*/name()), ',')", ",p,xml")]
    public async Task Evaluate_UndeclaredDefaultNamespace_LeavesOnlyTheXmlNode(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(Default + expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    public async Task Evaluate_ExplicitXmlDeclaration_AddsNoSecondXmlNode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string expression =
            "let $d := parse-xml('<a xmlns:xml=\"http://www.w3.org/XML/1998/namespace\"><b/></a>') return count($d/a/b/namespace::xml)";

        await Assert.That(Show(expression, XPathVersion.V40)).IsEqualTo("1");
    }

    [Test]
    public async Task Evaluate_NamespaceNodes_OfAnElementConstructedUnderXPath40_CarryTheXmlNode(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string expression = "count(parse-xml('<a/>')/a/namespace::*)";

        await Assert.That(Show(expression, XPathVersion.V40)).IsEqualTo("1");
        await Assert.That(Show(expression, XPathVersion.V31)).IsEqualTo("0");
    }

    [Test]
    [Arguments("for $e in element e { $d//c/namespace::xml } return count($e/namespace::*)", "1")]
    [Arguments("for $e in element e { $d//c/namespace::* } return count($e/namespace::*)", "3")]
    [Arguments("string(namespace-uri($d//c/namespace::xml))", "")]
    [Arguments("string(node-name($d//c/namespace::xml))", "xml")]
    [Arguments("count($d//c/namespace::xml/node-name())", "1")]
    [Arguments("count($d//c/namespace::*/node-name())", "3")]
    [Arguments("deep-equal($d//b/namespace::xml, $d//c/namespace::xml)", "true")]
    [Arguments("deep-equal($d//b/namespace::xml, $d//b/namespace::q)", "false")]
    [Arguments("count($d//c/namespace::xml/self::namespace-node())", "1")]
    [Arguments("count($d//c/namespace::xml/self::node())", "1")]
    [Arguments("count($d//c/namespace::xml/self::*)", "0")]
    [Arguments("count($d//c/namespace::xml/child::node())", "0")]
    [Arguments("count($d//c/namespace::xml/attribute::node())", "0")]
    [Arguments("count($d//c/namespace::xml/descendant-or-self::node())", "1")]
    [Arguments("count($d//c/namespace::xml/namespace::*)", "0")]
    [Arguments("count($d//c/namespace::{'xml'})", "1")]
    [Arguments("count($d//c/namespace::{'p'})", "1")]
    [Arguments("count($d//c/namespace::Q{}*)", "3")]
    [Arguments("count($d//c/namespace::xml[. = 'http://www.w3.org/XML/1998/namespace'])", "1")]
    [Arguments("count($d//c/namespace::xml/base-uri())", "0")]
    [Arguments("$d//c/namespace::xml/(. instance of namespace-node())", "true")]
    [Arguments("$d//c/namespace::xml/(. instance of element())", "false")]
    public async Task Evaluate_ImplicitXmlNode_BehavesAsANamespaceNodeUnderXPath40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(Doc + expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("element e { 't', $d//c/namespace::xml }", "XQTY0024")]
    [Arguments("document { $d//c/namespace::xml }", "XPTY0004")]
    [Arguments("serialize($d//c/namespace::xml)", "SENR0001")]
    public async Task Evaluate_ImplicitXmlNode_AsContentOrSerialized_RaisesTheErrorOfNamespaceNodes(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(Doc + expression, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    public async Task Evaluate_AdaptiveSerialization_WritesTheXmlNamespaceNode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Show(Doc + "serialize($d//c/namespace::xml, map { 'method': 'adaptive' })", XPathVersion.V40))
            .IsEqualTo("xmlns:xml=\"http://www.w3.org/XML/1998/namespace\"");
    }
}
