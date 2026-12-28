namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The default language of the calling context reaches the stylesheet that <c>fn:transform</c> runs.</summary>
public class XsltStylesheetRunnerDefaultLanguageTests
{
    private const string Stylesheet =
        "<xsl:stylesheet version=\"3.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">"
        + "<xsl:template match=\"/\"><xsl:value-of select=\"default-language()\"/></xsl:template></xsl:stylesheet>";

    private static string Run(string? language)
    {
        var node = XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(Stylesheet.AsSpan()).Document));
        var options = XdmMap
            .Empty.Put(XdmItem.FromString("stylesheet-node"), XdmSequence.Create(node))
            .Put(XdmItem.FromString("source-node"), XdmSequence.Create(node));
        using var context = new XPathEvaluationContext { DefaultLanguage = language };
        var result = new XsltStylesheetRunner().Transform(options.ToSequence(), context);
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(XdmItem.FromString("output"), out var output);
        _ = output[0].TryGetNode(out var document);
        return document.StringValue();
    }

    [Test]
    public async Task Transform_WithADefaultLanguageOnTheCallingContext_PassesItToTheStylesheet() =>
        await Assert.That(Run("fr-CA")).IsEqualTo("fr-CA");

    [Test]
    public async Task Transform_WithoutADefaultLanguageOnTheCallingContext_KeepsTheEngineDefault() =>
        await Assert.That(Run(null)).IsEqualTo("en");
}
