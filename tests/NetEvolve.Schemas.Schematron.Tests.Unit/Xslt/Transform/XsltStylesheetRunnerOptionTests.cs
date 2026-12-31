namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The options <c>enable-assertions</c> and <c>initial-mode</c> of <c>fn:transform</c>.</summary>
public class XsltStylesheetRunnerOptionTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static XdmSequence Node(string xml) =>
        XdmSequence.Create(XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan(), null, null).Document)));

    private static string Run(string body, string attributes, string key, XdmItem value)
    {
        var options = XdmMap
            .Empty.Put(
                XdmItem.FromString("stylesheet-node"),
                Node($"<xsl:stylesheet version=\"3.0\" {Xsl} {attributes}>{body}</xsl:stylesheet>")
            )
            .Put(XdmItem.FromString("source-node"), Node("<doc/>"))
            .Put(XdmItem.FromString(key), XdmSequence.Create(value))
            .ToSequence();
        using var context = new XPathEvaluationContext();
        try
        {
            var result = new XsltStylesheetRunner().Transform(options, context);
            _ = XdmMap.TryRead(in result, out var map);
            _ = map!.TryGet(XdmItem.FromString("output"), out var output);
            _ = output[0].TryGetNode(out var document);
            return document.StringValue();
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code.ToString();
        }
    }

    [Test]
    [Arguments(true, "XTMM9001")]
    [Arguments(false, "ok")]
    public async Task EnableAssertions_EvaluatesXslAssert(bool enabled, string expected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const string body = "<xsl:template match=\"/\"><xsl:assert test=\"false()\"/>ok</xsl:template>";

        await Assert.That(Run(body, "", "enable-assertions", XdmItem.FromBoolean(enabled))).IsEqualTo(expected);
    }

    [Test]
    public async Task InitialMode_XslUnnamed_IsTheUnnamedModeOfAStylesheetWithADefaultMode(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const string body =
            "<xsl:template match=\"/\" mode=\"m\">m</xsl:template>"
            + "<xsl:template match=\"/\" mode=\"#unnamed\">unnamed</xsl:template>";
        var name = XsdQName.Parse("xsl:unnamed".AsSpan(), new XslBindings()).Value;
        var unnamed = XdmItem.FromQName(new XdmQName(name, "xsl"));

        await Assert.That(Run(body, "default-mode=\"m\"", "initial-mode", unnamed)).IsEqualTo("unnamed");
    }

    private sealed class XslBindings : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> prefix, out string? namespaceName)
        {
            namespaceName = "http://www.w3.org/1999/XSL/Transform";
            return true;
        }
    }
}
