namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The XPath 4.0 option rules of <c>fn:transform</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49).</summary>
public class TransformFunction40Tests
{
    private static XdmSequence Options(string key, XdmSequence value) =>
        XdmMap.Empty.Put(XdmItem.FromString(key), value).ToSequence();

    private static string Code(XPathVersion version, XdmSequence options)
    {
        if (!Delta3Harness.TryResolve("transform", 1, out var function, version))
        {
            throw new InvalidOperationException("fn:transform#1 is not registered.");
        }

        using var context = new XPathEvaluationContext();
        context.Host.Transform = new EchoProvider();
        try
        {
            _ = function!.Call(context, [options]);
            return "none";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code.ToString();
        }
    }

    [Test]
    public async Task Transform_AStringKeyOfStylesheetParams_IsXpty0004InXPath40Only(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var parameters = XdmMap
            .Empty.Put(XdmItem.FromString("debug"), XdmSequence.Create(XdmItem.FromBoolean(true)))
            .ToSequence();
        var options = Options("stylesheet-params", parameters);

        await Assert.That(Code(XPathVersion.V40, options)).IsEqualTo("XPTY0004");
        await Assert.That(Code(XPathVersion.V31, options)).IsEqualTo("none");
    }

    [Test]
    public async Task Transform_AnUnrecognizedOptionWithoutANamespace_IsXpty0004InXPath40Only(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var options = Options("another-option", XdmSequence.Create(XdmItem.FromString("dummy")));

        await Assert.That(Code(XPathVersion.V40, options)).IsEqualTo("XPTY0004");
        await Assert.That(Code(XPathVersion.V31, options)).IsEqualTo("none");
    }

    [Test]
    [Arguments("cache")]
    [Arguments("enable-messages")]
    [Arguments("enable-trace")]
    [Arguments("trusted")]
    [Arguments("vendor-options")]
    [Arguments("xslt-version")]
    [Arguments("initial-mode")]
    public async Task Transform_ARecognizedOption_IsNotRejectedInXPath40(string name, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var options = Options(name, XdmSequence.Create(XdmItem.FromBoolean(false)));

        await Assert.That(Code(XPathVersion.V40, options)).IsNotEqualTo("XPTY0004");
    }

    [Test]
    public async Task Transform_AnOptionInANamespace_IsIgnoredInXPath40(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var options = Options("Q{http://example.com/vendor}tuning", XdmSequence.Create(XdmItem.FromString("x")));

        await Assert.That(Code(XPathVersion.V40, options)).IsEqualTo("none");
    }

    [Test]
    public async Task Transform_AQNameOptionKey_IsCheckedByItsNamespaceInXPath40(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var value = XdmSequence.Create(XdmItem.FromString("x"));
        var withoutNamespace = XdmMap
            .Empty.Put(XdmItem.FromQName(new XdmQName(new XsdQName(null, "another-option"), null)), value)
            .ToSequence();
        var recognized = XdmMap
            .Empty.Put(XdmItem.FromQName(new XdmQName(new XsdQName(null, "cache"), null)), value)
            .ToSequence();
        var vendor = XdmMap
            .Empty.Put(XdmItem.FromQName(new XdmQName(new XsdQName("http://example.com/vendor", "tuning"), "v")), value)
            .ToSequence();

        await Assert.That(Code(XPathVersion.V40, withoutNamespace)).IsEqualTo("XPTY0004");
        await Assert.That(Code(XPathVersion.V40, recognized)).IsNotEqualTo("XPTY0004");
        await Assert.That(Code(XPathVersion.V40, vendor)).IsEqualTo("none");
    }

    [Test]
    public async Task Transform_SourceLocation_WithoutAResolverIsRefused(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var options = Options(
            "source-location",
            XdmSequence.Create(XdmItem.FromString("http://example.com/source.xml"))
        );

        await Assert.That(Code(XPathVersion.V40, options)).IsEqualTo("FODC0002");
        await Assert.That(Code(XPathVersion.V31, options)).IsEqualTo("none");
    }

    [Test]
    public async Task Transform_ARelativeSourceLocation_IsLoadedAsTheInitialMatchSelection(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext
        {
            ResourceResolver = new DocumentsHarness.FakeResolver().Add(
                "http://example.com/dir/source.xml",
                "<d>content</d>"
            ),
        };
        context.Host.Transform = new EchoProvider();
        var function = new TransformFunction(new Uri("http://example.com/dir/"), version40: true);

        var result = function.Call(
            context,
            [Options("source-location", XdmSequence.Create(XdmItem.FromString("source.xml")))]
        );

        _ = XdmMap.TryRead(in result, out var map);
        await Assert.That(map!.TryGet(XdmItem.FromString("source-location"), out _)).IsFalse();
        await Assert.That(map.TryGet(XdmItem.FromString("initial-match-selection"), out var selection)).IsTrue();
        await Assert.That(selection[0].TryGetNode(out var node)).IsTrue();
        await Assert.That(node.StringValue()).IsEqualTo("content");
    }

    [Test]
    public async Task Transform_SourceLocationWithInitialMatchSelection_IsFoxt0002(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var options = XdmMap
            .Empty.Put(XdmItem.FromString("source-location"), XdmSequence.Create(XdmItem.FromString("a.xml")))
            .Put(XdmItem.FromString("initial-match-selection"), XdmSequence.Create(XdmItem.FromString("x")))
            .ToSequence();

        await Assert.That(Code(XPathVersion.V40, options)).IsEqualTo("FOXT0002");
    }

    private sealed class EchoProvider : IXPathTransformProvider
    {
        public XdmSequence Transform(in XdmSequence options, XPathEvaluationContext context) => options;
    }
}
