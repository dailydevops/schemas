namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>$options</c> parameter of <c>fn:path</c> (Functions and Operators 4.0, qt4cg/qtspecs commit
/// f0c99407a0db5b0f23fe892f2c6a66602aaece49): the options <c>origin</c>, <c>lexical</c>, <c>namespaces</c>, and <c>indexes</c>
/// exist in XPath 4.0 only, and the forms of XPath 3.1 and lower are unchanged.
/// </summary>
public class PathOptionsTests
{
    private const string Fn = "Q{http://www.w3.org/2005/xpath-functions}";

    // The document element is urn:x:a, with the attribute id, the attribute q:k, two urn:x:b children, urn:q:c, a comment, and a processing instruction.
    private const string Doc =
        "let $d := parse-xml('<a xmlns=\"urn:x\" xmlns:q=\"urn:q\" id=\"1\" q:k=\"2\"><b/><q:c/><b>t</b><!--c--><?pi d?></a>') return ";

    private const string Plain = "let $d := parse-xml('<r><s/><s/>t</r>') return ";

    private static string Show(string expression)
    {
        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    private static string Error(string expression) => ArrayFixture.Code(expression, XPathVersion.V40);

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    public async Task Registry_ResolvesTheOptionsFormInXPath40Only(int arity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve("path", arity, out _, XPathVersion.V40)).IsEqualTo(arity < 3);
        await Assert.That(Delta3Harness.TryResolve("path", arity, out _, XPathVersion.V31)).IsEqualTo(arity < 2);
        await Assert.That(Delta3Harness.TryResolve("path", arity, out _, XPathVersion.V30)).IsEqualTo(arity < 2);
        await Assert.That(Delta3Harness.TryResolve("path", arity, out _, XPathVersion.V20)).IsFalse();
    }

    [Test]
    public async Task TryCompile_OfTheOptionsFormBelowXPath40_Fails(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V31)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .Build();

        await Assert.That(XPathExpression.TryCompile("fn:path(., map{})", statics).Success).IsFalse();
    }

    [Test]
    // Without options, an empty map, and an empty sequence give the form of XPath 3.1.
    [Arguments(Doc + "path($d//*:b[2], map{})", "/Q{urn:x}a[1]/Q{urn:x}b[2]")]
    [Arguments(Doc + "path($d//*:b[2], ())", "/Q{urn:x}a[1]/Q{urn:x}b[2]")]
    [Arguments(Doc + "path($d//*:b[2], {})", "/Q{urn:x}a[1]/Q{urn:x}b[2]")]
    [Arguments(Doc + "path($d)", "/")]
    [Arguments(Doc + "path($d, map{'indexes': false()})", "/")]
    [Arguments(Doc + "path($d, map{'lexical': true()})", "/")]
    [Arguments(Doc + "path((), map{'indexes': false()})", "")]
    // indexes
    [Arguments(Doc + "path($d//*:b[2], map{'indexes': false()})", "/Q{urn:x}a/Q{urn:x}b")]
    [Arguments(Doc + "path($d//*:b[2], map{'indexes': true()})", "/Q{urn:x}a[1]/Q{urn:x}b[2]")]
    [Arguments(Doc + "path($d//text(), map{'indexes': false()})", "/Q{urn:x}a/Q{urn:x}b/text()")]
    [Arguments(Doc + "path($d//comment(), map{'indexes': false()})", "/Q{urn:x}a/comment()")]
    [Arguments(
        Doc + "path($d//processing-instruction(), map{'indexes': false()})",
        "/Q{urn:x}a/processing-instruction(pi)"
    )]
    [Arguments(Doc + "path($d//text())", "/Q{urn:x}a[1]/Q{urn:x}b[2]/text()[1]")]
    [Arguments(Doc + "path($d//@id, map{'indexes': false()})", "/Q{urn:x}a/@id")]
    // lexical
    [Arguments(Doc + "path($d//*:b[2], map{'lexical': true()})", "/a[1]/b[2]")]
    [Arguments(Doc + "path($d//*:c, map{'lexical': true()})", "/a[1]/q:c[1]")]
    [Arguments(Doc + "path($d//@*:k, map{'lexical': true()})", "/a[1]/@q:k")]
    [Arguments(Doc + "path($d//@id, map{'lexical': true()})", "/a[1]/@id")]
    [Arguments(Doc + "path($d//*:c, map{'lexical': true(), 'indexes': false()})", "/a/q:c")]
    [Arguments(Doc + "path($d//*:c, map{'lexical': false()})", "/Q{urn:x}a[1]/Q{urn:q}c[1]")]
    // namespaces
    [Arguments(Doc + "path($d//*:b[2], map{'namespaces': map{'p': 'urn:x'}})", "/p:a[1]/p:b[2]")]
    [Arguments(Doc + "path($d//*:c, map{'namespaces': map{'p': 'urn:x'}})", "/p:a[1]/Q{urn:q}c[1]")]
    [Arguments(Doc + "path($d//@*:k, map{'namespaces': map{'p': 'urn:x'}})", "/p:a[1]/@Q{urn:q}k")]
    [Arguments(Doc + "path($d//@*:k, map{'namespaces': map{'p': 'urn:q'}})", "/Q{urn:x}a[1]/@p:k")]
    [Arguments(Doc + "path($d//@id, map{'namespaces': map{'p': 'urn:x'}})", "/p:a[1]/@id")]
    [Arguments(Doc + "path($d//*:b[2], map{'namespaces': map{'': 'urn:x'}})", "/a[1]/b[2]")]
    [Arguments(Doc + "path($d//*:c, map{'namespaces': map{'': 'urn:x'}})", "/a[1]/Q{urn:q}c[1]")]
    [Arguments(Doc + "path($d//@*:k, map{'namespaces': map{'': 'urn:q'}})", "/Q{urn:x}a[1]/@Q{urn:q}k")]
    [Arguments(Doc + "path($d//*:b[2], map{'namespaces': map{'': 'urn:x', 'p': 'urn:x'}})", "/p:a[1]/p:b[2]")]
    [Arguments(Doc + "path($d//*:b[2], map{'namespaces': map{'p': xs:anyURI('urn:x')}})", "/p:a[1]/p:b[2]")]
    [Arguments(Doc + "path($d//*:b[2], map{'namespaces': in-scope-namespaces($d/*)})", "/a[1]/b[2]")]
    [Arguments(Doc + "path($d//*:c, map{'namespaces': in-scope-namespaces($d/*)})", "/a[1]/q:c[1]")]
    [Arguments(Doc + "path($d//*:b[2], map{'namespaces': map{}})", "/Q{urn:x}a[1]/Q{urn:x}b[2]")]
    [Arguments(Plain + "path($d//s[2], map{})", "/Q{}r[1]/Q{}s[2]")]
    [Arguments(Plain + "path($d//s[2], map{'namespaces': map{}})", "/r[1]/s[2]")]
    [Arguments(Plain + "path($d//s[2], map{'namespaces': map{'': ''}})", "/r[1]/s[2]")]
    [Arguments(Plain + "path($d//s[2], map{'namespaces': map{'p': 'urn:x'}})", "/r[1]/s[2]")]
    [Arguments(Plain + "path($d//s[2], map{'namespaces': map{'': 'urn:x'}})", "/Q{}r[1]/Q{}s[2]")]
    [Arguments(Plain + "path($d//s[2], map{'lexical': true(), 'namespaces': map{'': 'urn:x'}})", "/r[1]/s[2]")]
    [Arguments(Plain + "path($d//text(), map{'namespaces': map{'p': 'urn:x'}})", "/r[1]/text()[1]")]
    // the namespace axis
    [Arguments(Doc + "path($d/*/namespace::q)", "/Q{urn:x}a[1]/namespace::q")]
    [Arguments(Doc + "path($d/*/namespace::q, map{'lexical': true()})", "/a[1]/namespace::q")]
    [Arguments(
        Doc + "path($d/*/namespace::*[local-name() = ''])",
        "/Q{urn:x}a[1]/namespace::*[" + Fn + "local-name()=\"\"]"
    )]
    [Arguments(
        Doc + "path($d/*/namespace::*[local-name() = ''], map{'lexical': true()})",
        "/a[1]/namespace::*[fn:local-name()=\"\"]"
    )]
    [Arguments(
        Doc
            + "path($d/*/namespace::*[local-name() = ''], map{'namespaces': map{'f': 'http://www.w3.org/2005/xpath-functions'}})",
        "/Q{urn:x}a[1]/namespace::*[f:local-name()=\"\"]"
    )]
    [Arguments(
        Doc
            + "path($d/*/namespace::*[local-name() = ''], map{'namespaces': map{'': 'http://www.w3.org/2005/xpath-functions'}})",
        "/Q{urn:x}a[1]/namespace::*[local-name()=\"\"]"
    )]
    // origin
    [Arguments(Doc + "path($d//*:b[2], map{'origin': $d})", "Q{urn:x}a[1]/Q{urn:x}b[2]")]
    [Arguments(Doc + "path($d//*:b[2], map{'origin': $d/*})", "Q{urn:x}b[2]")]
    [Arguments(Doc + "path($d//@id, map{'origin': $d/*})", "@id")]
    [Arguments(Doc + "path($d//@id, map{'origin': $d/*, 'lexical': true()})", "@id")]
    [Arguments(Doc + "path($d//*:b[2], map{'origin': $d/*, 'indexes': false()})", "Q{urn:x}b")]
    [Arguments(Doc + "path($d//*:b[2], map{'origin': $d/*, 'namespaces': map{'p': 'urn:x'}})", "p:b[2]")]
    [Arguments(Doc + "path($d//*:b[2], map{'origin': ()})", "/Q{urn:x}a[1]/Q{urn:x}b[2]")]
    [Arguments(Doc + "path((), map{'origin': $d})", "")]
    [Arguments(Doc + "path((), map{'origin': $d//*:b[1]})", "")]
    [Arguments(Doc + "path($d//text(), map{'origin': $d//*:b[2]})", "text()[1]")]
    public async Task Path_WithOptions_ReturnsThePathOfTheDraft(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(expression)).IsEqualTo(expected);
    }

    [Test]
    // The origin must be a proper ancestor of the node.
    [Arguments(Doc + "path($d, map{'origin': $d})", "FOPA0001")]
    [Arguments(Doc + "path($d/*, map{'origin': $d/*})", "FOPA0001")]
    [Arguments(Doc + "path($d//*:b[2], map{'origin': $d//*:b[1]})", "FOPA0001")]
    [Arguments(Doc + "path($d//*:b[1], map{'origin': $d//*:b[2]})", "FOPA0001")]
    [Arguments(Doc + "path($d//@id, map{'origin': $d//*:b[1]})", "FOPA0001")]
    [Arguments(Doc + "path($d//*:b[2], map{'origin': parse-xml('<z/>')})", "FOPA0001")]
    [Arguments(Doc + "path($d, map{'origin': $d/*})", "FOPA0001")]
    // Options that are no options.
    [Arguments(Doc + "path($d, 1)", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'unknown': 1})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'lexical': 'yes'})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'lexical': (true(), false())})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'lexical': ()})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'indexes': 1})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'origin': 1})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'origin': ($d, $d)})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'origin': jtree([1])})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'namespaces': 1})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'namespaces': map{'p': 1}})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'namespaces': map{1: 'urn:x'}})", "XPTY0004")]
    [Arguments(Doc + "path($d, map{'namespaces': (map{}, map{})})", "XPTY0004")]
    // The options are checked even when there is no node.
    [Arguments(Doc + "path((), map{'unknown': 1})", "XPTY0004")]
    [Arguments(Doc + "path((), map{'lexical': 'yes'})", "XPTY0004")]
    // The node of a call is a node, and a JNode is out of scope.
    [Arguments("path(1, map{})", "XPTY0004")]
    [Arguments("path(jtree([ 1 ])/*, map{})", "XPTY0004")]
    public async Task Path_WithBadArguments_RaisesTheError(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(expression)).IsEqualTo(expected);
    }

    [Test]
    // The option parameter conventions: a key may be an untyped or URI value, and a key that is a QName in a namespace belongs to the implementation.
    [Arguments(Doc + "path($d/*, map{xs:untypedAtomic('lexical'): true()})", "/a[1]")]
    [Arguments(Doc + "path($d/*, map{xs:anyURI('lexical'): true()})", "/a[1]")]
    [Arguments(Doc + "path($d/*, map{QName('urn:z', 'z:other'): 1})", "/Q{urn:x}a[1]")]
    [Arguments(Doc + "path($d/*, map{'lexical': xs:untypedAtomic('true')})", "/a[1]")]
    [Arguments(Doc + "path($d/*, map{'indexes': xs:untypedAtomic('false')})", "/Q{urn:x}a")]
    public async Task Path_ReadsTheOptionsByTheOptionParameterConventions(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(Doc + "for $n in $d//*:b return path($n, map{'lexical': true()})", "/a[1]/b[1]|/a[1]/b[2]")]
    [Arguments(Doc + "$d//*:b[2] => path(map{'indexes': false()})", "/Q{urn:x}a/Q{urn:x}b")]
    [Arguments(Doc + "$d//*:b[2] ! path(options := map{'lexical': true()})", "/a[1]/b[2]")]
    [Arguments(Doc + "path(node := $d//*:b[2], options := map{'lexical': true()})", "/a[1]/b[2]")]
    [Arguments(Doc + "(path#2)($d//*:b[2], map{'lexical': true()})", "/a[1]/b[2]")]
    [Arguments(Doc + "path(?, map{'lexical': true()})(())", "")]
    [Arguments(Doc + "path(?, map{'lexical': true()})($d//*:b[2])", "/a[1]/b[2]")]
    [Arguments(Doc + "path($d//*:b[2], ?)(map{'lexical': true()})", "/a[1]/b[2]")]
    [Arguments(Doc + "let $f := $d//*:b[2] ! path(options := ?) return $f(map{'lexical': true()})", "/a[1]/b[2]")]
    [Arguments("path(node := ?, options := ?) instance of function(node()?, map(*)?) as xs:string?", "true")]
    public async Task Path_WithKeywordsAndPartialApplication_UsesTheOptions(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Show(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task Path_ForATreeWithoutADocumentNode_NamesTheRootFunctionByTheOptions(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var builder = new XmlTreeBuilder();
        var names = builder.Names;
        builder.StartElement(names.Intern("", "r", ""), default);
        builder.EndAttributes();
        builder.StartElement(names.Intern("", "k", ""), default);
        builder.EndAttributes();
        builder.EndElement(names.Intern("", "k", ""));
        builder.EndElement(names.Intern("", "r", ""));
        var root = new XPathNode(builder.Complete().Document);
        var child = Delta3Harness.Child(root, 0);

        string Path(XPathNode node, string options) =>
            Delta3Harness.Show(
                Delta3Harness.Call("path", XPathVersion.V40, Delta3Harness.Nodes(node), Options(options))
            );

        await Assert.That(Path(child, "map{}")).IsEqualTo(Fn + "root()/Q{}k[1]");
        await Assert.That(Path(child, "map{'lexical': true()}")).IsEqualTo("fn:root()/k[1]");
        await Assert.That(Path(root, "map{'lexical': true()}")).IsEqualTo("fn:root()");
        await Assert.That(Path(child, "map{'indexes': false()}")).IsEqualTo(Fn + "root()/Q{}k");
        await Assert
            .That(Path(child, "map{'namespaces': map{'f': 'http://www.w3.org/2005/xpath-functions'}}"))
            .IsEqualTo("f:root()/k[1]");
        await Assert
            .That(Path(child, "map{'namespaces': map{'': 'http://www.w3.org/2005/xpath-functions'}}"))
            .IsEqualTo("root()/Q{}k[1]");
        await Assert
            .That(
                Path(child, "map{'namespaces': map{'f': 'http://www.w3.org/2005/xpath-functions'}, 'lexical': true()}")
            )
            .IsEqualTo("fn:root()/k[1]");
        await Assert.That(Path(child, "map{'origin': ()}")).IsEqualTo(Fn + "root()/Q{}k[1]");
    }

    private static XdmSequence Options(string expression)
    {
        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return compiled.Evaluate(context).Materialize();
    }
}
