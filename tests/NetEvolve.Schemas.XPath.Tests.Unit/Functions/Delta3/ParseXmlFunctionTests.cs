namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:parse-xml</c> and <c>fn:parse-xml-fragment</c> (Functions and Operators 3.1, 14.9): a string parsed into a document node
/// with the secure reader defaults of the XML package.
/// </summary>
public class ParseXmlFunctionTests
{
    [Test]
    [Arguments("parse-xml")]
    [Arguments("parse-xml-fragment")]
    public async Task Registry_ResolvesInXPath30AndLater_ButNotInXPath20(
        string local,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve(local, 1, out _, XPathVersion.V20)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(local, 1, out _, XPathVersion.V30)).IsTrue();
        await Assert.That(Delta3Harness.TryResolve(local, 1, out _, XPathVersion.V31)).IsTrue();
    }

    [Test]
    [Arguments("fn:parse-xml('<a/>')")]
    [Arguments("fn:parse-xml-fragment('<a/>')")]
    public async Task TryCompile_InXPath20_ReturnsXpst0017(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V20)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .Build();

        await Assert.That(XPathExpression.TryCompile(query, statics).Diagnostic.Code).IsEqualTo("XPST0017");
    }

    [Test]
    public async Task ParseXml_ReturnsADocumentNodeWithTheDocumentElement(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Delta3Harness.Call(
            "parse-xml",
            Delta3Harness.Str("<?xml version=\"1.0\"?><a x=\"1\"><b>t</b><!--c--></a>")
        );

        await Assert.That(result.Count).IsEqualTo(1);
        _ = result[0].TryGetNode(out var document);
        await Assert.That(document.Kind).IsEqualTo(XdmNodeKind.Document);
        var a = Delta3Harness.Child(document, 0);
        await Assert.That(a.Kind).IsEqualTo(XdmNodeKind.Element);
        await Assert.That(a.StringValue()).IsEqualTo("t");
        await Assert.That(Delta3Harness.Child(a, 1).Kind).IsEqualTo(XdmNodeKind.Comment);
        await Assert.That(document.BaseUri()).IsNull();
    }

    [Test]
    public async Task ParseXml_ForTheEmptySequence_ReturnsTheEmptySequence(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.Call("parse-xml", XdmSequence.Empty).Count).IsEqualTo(0);
        await Assert.That(Delta3Harness.Call("parse-xml-fragment", XdmSequence.Empty).Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("<a>")]
    [Arguments("<a></b>")]
    [Arguments("<a/><b/>")]
    [Arguments("text")]
    [Arguments("")]
    [Arguments("<a>&undefined;</a>")]
    [Arguments("<!DOCTYPE a [<!ENTITY e SYSTEM \"http://example.invalid/e.xml\">]><a>&e;</a>")]
    public async Task ParseXml_ForInputThatIsNotAWellFormedDocument_RaisesFODC0006(
        string input,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.ErrorOf("parse-xml", Delta3Harness.Str(input))).IsEqualTo("FODC0006");
    }

    [Test]
    [Arguments("<a/><b/>text", "Element|Element|Text")]
    [Arguments("text", "Text")]
    [Arguments("a<b/>c", "Text|Element|Text")]
    [Arguments("<!--c--><?pi d?>", "Comment|ProcessingInstruction")]
    [Arguments("<?xml version=\"1.0\" encoding=\"utf-8\"?>t", "Text")]
    [Arguments("", "")]
    public async Task ParseXmlFragment_ReturnsADocumentNodeWithTheTopLevelNodes(
        string input,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Delta3Harness.Call("parse-xml-fragment", Delta3Harness.Str(input));

        await Assert.That(result.Count).IsEqualTo(1);
        _ = result[0].TryGetNode(out var document);
        await Assert.That(document.Kind).IsEqualTo(XdmNodeKind.Document);
        var kinds = new System.Collections.Generic.List<string>();
        for (var child = document.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            kinds.Add(child.Kind.ToString());
        }

        await Assert.That(string.Join("|", kinds)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<a>")]
    [Arguments("<a></b>")]
    [Arguments("</w><x/><w>")]
    [Arguments("</w>")]
    [Arguments("<!DOCTYPE a [<!ENTITY e \"x\">]><a>&e;</a>")]
    [Arguments("<a>&undefined;</a>")]
    [Arguments("<?xml version='1.0'?><a/>")]
    [Arguments("<?xml version='1.0' encoding='utf-8' standalone='yes'?><a/>")]
    public async Task ParseXmlFragment_ForInputThatIsNotWellFormed_RaisesFODC0006(
        string input,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.ErrorOf("parse-xml-fragment", Delta3Harness.Str(input))).IsEqualTo("FODC0006");
    }

    [Test]
    public async Task ParseXmlFragment_KeepsTheStringValueOfTheContent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Delta3Harness.Call("parse-xml-fragment", Delta3Harness.Str("x<a xmlns=\"urn:x\">y</a>z"));

        _ = result[0].TryGetNode(out var document);
        await Assert.That(document.StringValue()).IsEqualTo("xyz");
        await Assert.That(Delta3Harness.Show(Delta3Harness.Call("path", result))).IsEqualTo("/");
        await Assert
            .That(Delta3Harness.Show(Delta3Harness.Call("path", Delta3Harness.Nodes(Delta3Harness.Child(document, 1)))))
            .IsEqualTo("/Q{urn:x}a[1]");
    }

    [Test]
    public async Task ParseXml_OfAFunctionThatHoldsAStaticBaseUri_GivesTheDocumentThatBaseUri(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var baseUri = new Uri("http://example.com/base/");
        var xml = Delta3Harness.Str("<a><b/></a>");
        using var context = new XPathEvaluationContext();

        var whole = new ParseXmlFunction(baseUri).Call(context, [xml]);
        var fragment = new ParseXmlFragmentFunction(baseUri).Call(context, [xml]);
        var relative = new ParseXmlFunction(new Uri("base.xml", UriKind.Relative)).Call(context, [xml]);

        _ = whole[0].TryGetNode(out var wholeNode);
        _ = fragment[0].TryGetNode(out var fragmentNode);
        _ = relative[0].TryGetNode(out var relativeNode);
        await Assert.That(wholeNode.BaseUri()).IsEqualTo(baseUri);
        await Assert.That(Delta3Harness.Child(wholeNode, 0).BaseUri()).IsEqualTo(baseUri);
        await Assert.That(fragmentNode.BaseUri()).IsEqualTo(baseUri);
        await Assert.That(relativeNode.BaseUri()).IsNull();
    }

    [Test]
    public async Task ParseXml_OfADocumentTypeDeclaration_ExpandsTheInternalEntitiesAndAppliesTheDefaults(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Delta3Harness.Call(
            "parse-xml",
            Delta3Harness.Str("<!DOCTYPE a [<!ENTITY e \"x\"><!ATTLIST a k CDATA \"d\">]><a>&e;</a>")
        );

        _ = result[0].TryGetNode(out var document);
        var a = Delta3Harness.Child(document, 0);
        await Assert.That(a.StringValue()).IsEqualTo("x");
        await Assert.That(a.FirstAttribute().StringValue()).IsEqualTo("d");
    }

    [Test]
    public async Task ParseXml_ResolvedThroughAStaticContextWithABaseUri_GivesTheDocumentThatBaseUri(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var baseUri = new Uri("http://example.com/base/doc.xml");
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V31).WithBaseUri(baseUri).Build();
        using var context = new XPathEvaluationContext();

        foreach (var local in new[] { "parse-xml", "parse-xml-fragment" })
        {
            var found = FunctionCatalog.Default.Registry.TryResolve(
                statics,
                new XPathQName("http://www.w3.org/2005/xpath-functions", local),
                1,
                XPathHostRequirements.None,
                out var function
            );
            var result = function!.Call(context, [Delta3Harness.Str("<a/>")]);

            _ = result[0].TryGetNode(out var node);
            await Assert.That(found).IsTrue();
            await Assert.That(node.BaseUri()).IsEqualTo(baseUri);
        }
    }

    [Test]
    [Arguments("base-uri(parse-xml('<a>foo</a>')) eq static-base-uri()")]
    [Arguments("empty(document-uri(parse-xml('<a>foo</a>')))")]
    public async Task ParseXml_UnderAStaticBaseUri_HasTheBaseUriAndNoDocumentUri(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();

        var result = Evaluate(query, context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetBoolean(out var value);
        await Assert.That(value).IsTrue();
    }

    [Test]
    public async Task ParseXml_OfAnExternalEntity_IsDeniedByDefault(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(
            "http://example.com/base/foo.entity",
            System.Text.Encoding.UTF8.GetBytes("<bar>baz</bar>")
        );
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        var result = Evaluate(ExternalEntityQuery, context);

        await Assert.That(context.AllowExternalEntities).IsFalse();
        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Diagnostic.Code).IsEqualTo("FODC0006");
    }

    [Test]
    public async Task ParseXml_OfAnExternalEntity_WithTheOptInAndAResolver_ResolvesItAgainstTheStaticBaseUri(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(
            "http://example.com/base/foo.entity",
            System.Text.Encoding.UTF8.GetBytes("<bar>baz</bar>")
        );
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };

        var result = Evaluate("string(" + ExternalEntityQuery + ")", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetString(out var value);
        await Assert.That(value).IsEqualTo("baz");
    }

    [Test]
    public async Task ParseXml_OfAnExternalEntity_WithTheOptInButWithoutAResolver_IsStillDenied(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext { AllowExternalEntities = true };

        var result = Evaluate(ExternalEntityQuery, context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Diagnostic.Code).IsEqualTo("FODC0006");
    }

    [Test]
    public async Task ParseXml_OfAnExternalSubset_WithTheOptIn_ReadsAsWithoutIt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, AllowExternalEntities = true };

        var result = Evaluate("string(parse-xml('<!DOCTYPE a SYSTEM \"a.dtd\"><a>x</a>'))", context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    [Arguments("parse-xml(unparsed-text('missing.xml'), '###/atomic.xml')")]
    [Arguments("parse-xml(unparsed-text('missing.xml'), 'file:/test/atomic.xml')")]
    public async Task ParseXml_WithAStringAsOptions_ReportsTheTypeErrorBeforeTheFirstArgumentIsRead(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40).Build();
        var compiled = XPathExpression.TryCompile(query, statics, XPathEngine.AllSlots);
        using var context = new XPathEvaluationContext();
        var code = compiled.Expression is { } expression
            ? expression.TryEvaluate(context).Diagnostic.Code
            : compiled.Diagnostic.Code;

        await Assert.That(code).IsEqualTo("XPTY0004");
    }

    private const string ExternalEntityQuery =
        "parse-xml(\"<!DOCTYPE a [<!ELEMENT a (#PCDATA)><!ENTITY foo SYSTEM 'foo.entity'>]><a>&foo;</a>\")";

    private static XPathResult Evaluate(string query, XPathEvaluationContext context)
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V31)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithBaseUri(new Uri("http://example.com/base/"))
            .Build();
        var compiled = XPathExpression.TryCompile(query, statics, XPathEngine.AllSlots);
        return compiled.Expression!.TryEvaluate(context);
    }
}
