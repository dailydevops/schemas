namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The <c>requested-properties</c> option of <c>fn:transform</c> (F&amp;O 3.1, 16.6).</summary>
public class XsltStylesheetRunnerRequestedPropertiesTests
{
    private const string Vendor = "Q{http://www.w3.org/1999/XSL/Transform}vendor";

    private static string Code(string name, XdmItem wanted) =>
        Code(XdmMap.Empty.Put(XdmItem.FromString(name), XdmSequence.Create(wanted)).ToSequence());

    private static string Code(XdmSequence properties)
    {
        var xsl =
            "<xsl:stylesheet version=\"3.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:template match=\"/\">x</xsl:template></xsl:stylesheet>";
        var node = XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xsl.AsSpan()).Document));
        var options = XdmMap
            .Empty.Put(XdmItem.FromString("stylesheet-node"), XdmSequence.Create(node))
            .Put(XdmItem.FromString("source-node"), XdmSequence.Create(node))
            .Put(XdmItem.FromString("requested-properties"), properties);
        using var context = new XPathEvaluationContext();
        try
        {
            _ = new XsltStylesheetRunner().Transform(options.ToSequence(), context);
            return "none";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code.ToString();
        }
    }

    [Test]
    public async Task RequestedProperty_EqualToTheSystemProperty_IsAccepted() =>
        await Assert.That(Code(Vendor, XdmItem.FromString("NetEvolve"))).IsEqualTo("none");

    [Test]
    public async Task RequestedProperty_DifferentFromTheSystemProperty_IsFoxt0001() =>
        await Assert.That(Code(Vendor, XdmItem.FromString("Other"))).IsEqualTo("FOXT0001");

    [Test]
    public async Task RequestedProperty_Unknown_IsFoxt0001() =>
        await Assert.That(Code("Q{urn:t}nope", XdmItem.FromString("yes"))).IsEqualTo("FOXT0001");

    [Test]
    public async Task RequestedProperty_Boolean_IsComparedAsText() =>
        await Assert
            .That(Code("Q{http://www.w3.org/1999/XSL/Transform}is-schema-aware", XdmItem.FromBoolean(true)))
            .IsEqualTo("FOXT0001");

    [Test]
    public async Task RequestedProperty_Integer_IsComparedAsText() =>
        await Assert.That(Code(Vendor, XdmItem.FromInteger(1))).IsEqualTo("FOXT0001");

    [Test]
    public async Task RequestedProperties_NotAMap_IsRejected() =>
        await Assert.That(Code(XdmSequence.Create(XdmItem.FromString("x")))).IsNotEqualTo("none");
}
