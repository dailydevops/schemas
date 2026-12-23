namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The attributes <c>version</c>, <c>standalone</c>, <c>doctype-public</c>, and <c>doctype-system</c> of <c>xsl:output</c> (#33, XSLT 3.0
/// section 26) for the results of <c>fn:transform</c> with the delivery format <c>serialized</c>.
/// </summary>
public class XsltOutputXmlDeclarationTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string BaseUri = "urn:test:out/";

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static string Stylesheet(string body) => $"<xsl:stylesheet version=\"3.0\" {Xsl}>{body}</xsl:stylesheet>";

    private const string Principal = "<xsl:template match=\"/\"><out/></xsl:template>";

    private static string Run(string stylesheet, string key, XdmMap? parameters = null)
    {
        var entries = XdmMap
            .Empty.Put(Text("stylesheet-node"), XdmSequence.Create(Node(stylesheet)))
            .Put(Text("source-node"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("delivery-format"), XdmSequence.Create(Text("serialized")))
            .Put(Text("base-output-uri"), XdmSequence.Create(Text(BaseUri)));
        if (parameters is not null)
        {
            entries = entries.Put(Text("serialization-params"), parameters.ToSequence());
        }

        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(entries.ToSequence(), context);
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text(key), out var value);
        _ = value[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    public async Task Version_AndStandalone_AreWrittenInTheDeclaration() =>
        await Assert
            .That(Run(Stylesheet("<xsl:output version=\"1.1\" standalone=\"yes\"/>" + Principal), BaseUri))
            .IsEqualTo("<?xml version=\"1.1\" encoding=\"UTF-8\" standalone=\"yes\"?><out/>");

    [Test]
    [Arguments("no", " standalone=\"no\"")]
    [Arguments("false", " standalone=\"no\"")]
    [Arguments("1", " standalone=\"yes\"")]
    [Arguments("omit", "")]
    public async Task Standalone_AcceptsTheValuesOfTheSpecification(string value, string expected) =>
        await Assert
            .That(Run(Stylesheet($"<xsl:output standalone=\"{value}\"/>" + Principal), BaseUri))
            .IsEqualTo($"<?xml version=\"1.0\" encoding=\"UTF-8\"{expected}?><out/>");

    [Test]
    public async Task DoctypeSystem_IsWrittenBeforeTheRootElement() =>
        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:output omit-xml-declaration=\"yes\" doctype-system=\"o.dtd\"/>" + Principal),
                    BaseUri
                )
            )
            .IsEqualTo("<!DOCTYPE out SYSTEM \"o.dtd\"><out/>");

    [Test]
    public async Task DoctypePublicAndSystem_OfANamedDefinition_ApplyToAResultDocument() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:output name=\"n\" omit-xml-declaration=\"yes\" doctype-public=\"-//X//DTD O//EN\" doctype-system=\"o.dtd\"/>"
                            + "<xsl:template match=\"/\"><xsl:result-document href=\"o\" format=\"n\"><out/></xsl:result-document></xsl:template>"
                    ),
                    BaseUri + "o"
                )
            )
            .IsEqualTo("<!DOCTYPE out PUBLIC \"-//X//DTD O//EN\" \"o.dtd\"><out/>");

    [Test]
    public async Task Attributes_OfTheInstruction_OverrideTheDefinition() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:output name=\"n\" omit-xml-declaration=\"no\" version=\"1.0\"/>"
                            + "<xsl:template match=\"/\"><xsl:result-document href=\"o\" format=\"n\" version=\"1.1\"><out/></xsl:result-document></xsl:template>"
                    ),
                    BaseUri + "o"
                )
            )
            .IsEqualTo("<?xml version=\"1.1\" encoding=\"UTF-8\"?><out/>");

    [Test]
    public async Task SerializationParams_OverrideTheDeclaration()
    {
        var parameters = XdmMap.Empty.Put(Text("doctype-system"), XdmSequence.Create(Text("other.dtd")));

        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:output omit-xml-declaration=\"yes\" doctype-system=\"o.dtd\"/>" + Principal),
                    BaseUri,
                    parameters
                )
            )
            .IsEqualTo("<!DOCTYPE out SYSTEM \"other.dtd\"><out/>");
    }

    [Test]
    public async Task WithoutThem_TheDeclarationIsTheDefault() =>
        await Assert
            .That(Run(Stylesheet(Principal), BaseUri))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><out/>");
}
