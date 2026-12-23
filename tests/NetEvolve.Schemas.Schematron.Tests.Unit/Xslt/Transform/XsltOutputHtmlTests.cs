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
/// The attributes <c>doctype-public</c>, <c>doctype-system</c>, <c>html-version</c>, <c>include-content-type</c>,
/// <c>media-type</c>, and <c>escape-uri-attributes</c> of <c>xsl:output</c> (#33, XSLT 3.0 section 26) for the html and xhtml
/// methods, for the results of <c>fn:transform</c> with the delivery format <c>serialized</c>.
/// </summary>
public class XsltOutputHtmlTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string BaseUri = "urn:test:out/";

    private const string Principal =
        "<xsl:template match=\"/\"><html><head/><body><a href=\"caf\u00e9\">x</a></body></html></xsl:template>";

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static string Stylesheet(string body) => $"<xsl:stylesheet version=\"3.0\" {Xsl}>{body}</xsl:stylesheet>";

    private static string Run(string stylesheet)
    {
        var entries = XdmMap
            .Empty.Put(Text("stylesheet-node"), XdmSequence.Create(Node(stylesheet)))
            .Put(Text("source-node"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("delivery-format"), XdmSequence.Create(Text("serialized")))
            .Put(Text("base-output-uri"), XdmSequence.Create(Text(BaseUri)));

        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(entries.ToSequence(), context);
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text(BaseUri), out var value);
        _ = value[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    public async Task Html_DoctypeAttributes_AreWritten() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:output method=\"html\" html-version=\"4.01\" doctype-public=\"-//W3C//DTD HTML 4.01//EN\" "
                            + "doctype-system=\"http://www.w3.org/TR/html4/strict.dtd\" include-content-type=\"no\"/>"
                            + Principal
                    )
                )
            )
            .IsEqualTo(
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">"
                    + "<html><head></head><body><a href=\"caf%C3%A9\">x</a></body></html>"
            );

    [Test]
    public async Task Html_Default_IsHtml5WithContentTypeAndEscapedUris() =>
        await Assert
            .That(Run(Stylesheet("<xsl:output method=\"html\"/>" + Principal)))
            .IsEqualTo(
                "<!DOCTYPE html><html><head><meta charset=\"UTF-8\"></head><body><a href=\"caf%C3%A9\">x</a></body></html>"
            );

    [Test]
    public async Task Html_MediaTypeAndHtmlVersion4_WriteAnHttpEquivMeta() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:output method=\"html\" html-version=\"4.0\" media-type=\"text/x-page\" "
                            + "escape-uri-attributes=\"no\"/>"
                            + Principal
                    )
                )
            )
            .IsEqualTo(
                "<html><head><meta http-equiv=\"Content-Type\" content=\"text/x-page; charset=UTF-8\"></head>"
                    + "<body><a href=\"caf\u00e9\">x</a></body></html>"
            );
}
