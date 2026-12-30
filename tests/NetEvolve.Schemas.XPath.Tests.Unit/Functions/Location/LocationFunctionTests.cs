namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Location;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:location</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49): elements report their
/// position, every other node the empty sequence.
/// </summary>
public class LocationFunctionTests
{
    private const string Xml = "<a x='1'>\n  <b/>\n  <!--c--><?p d?>t</a>";

    private const string Uri = "http://example.com/doc.xml";

    private static string Evaluate(string expression, string? documentUri = Uri)
    {
        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V40, out var diagnostic);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        var document = new XPathNode(
            XmlDocumentLoader
                .LoadFromMemory(Xml.AsMemory(), baseUri: documentUri is null ? null : new System.Uri(documentUri))
                .Document
        );
        context.SetContextItem(XdmItem.FromNode(in document));

        try
        {
            return Delta3Harness.Show(compiled.Evaluate(context));
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    [Arguments("string(location(/a)?system-id)", Uri)]
    [Arguments("count(location(/a)?public-id)", "0")]
    [Arguments("location(/a)?line-number", "1")]
    [Arguments("location(/a)?column-number", "1")]
    [Arguments("location(/a/b)?line-number", "2")]
    [Arguments("location(/a/b)?column-number", "3")]
    [Arguments("/a/b/location()?line-number", "2")]
    [Arguments("location(/a) instance of fn:location-record", "true")]
    [Arguments("location(/a)?system-id instance of xs:anyURI", "true")]
    public async Task Element_HasLocation(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Evaluate(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task Element_WithoutDocumentUri_HasEmptySystemId(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Evaluate("count(location(/a)?system-id)", null)).IsEqualTo("0");
    }

    [Test]
    [Arguments("location(())")]
    [Arguments("location()")]
    [Arguments("location(/)")]
    [Arguments("location(/a/@x)")]
    [Arguments("location(/a/text()[1])")]
    [Arguments("location(/a/comment())")]
    [Arguments("location(/a/processing-instruction())")]
    [Arguments("location(/a/namespace::*[1])")]
    [Arguments("location(parse-xml-fragment('<b/>')/b)")]
    public async Task OtherNode_HasNoLocation(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Evaluate($"count({expression})")).IsEqualTo("0");
    }

    [Test]
    [Arguments("1 ! location()", "XPTY0004")]
    [Arguments("location(1)", "XPTY0004")]
    [Arguments("location(jtree([1]))", "XPTY0004")]
    public async Task InvalidArgument_Raises(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Evaluate(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task AbsentContextItem_Raises(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code("location()", XPathVersion.V40)).IsEqualTo("XPDY0002");
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    public async Task Registry_ResolvesInXPath40Only(int arity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve("location", arity, out _, XPathVersion.V31)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("location", arity, out _, XPathVersion.V40)).IsTrue();
    }
}
