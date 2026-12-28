namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>json-node-output-method</c> parameter of <c>xsl:output</c> and <c>xsl:result-document</c> for the serialized results of
/// <c>fn:transform</c> (#33, XSLT 3.0 section 26).
/// </summary>
public class XsltOutputJsonTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string BaseUri = "urn:test:out/";
    private const string Content = "<e>x</e>";

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmSequence Node(string xml) =>
        XdmSequence.Create(XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document)));

    private static string Run(string body, string key)
    {
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), Node($"<xsl:stylesheet version=\"3.0\" {Xsl}>{body}</xsl:stylesheet>"))
            .Put(Text("source-node"), Node("<a/>"))
            .Put(Text("delivery-format"), XdmSequence.Create(Text("serialized")))
            .Put(Text("base-output-uri"), XdmSequence.Create(Text(BaseUri)));
        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(options.ToSequence(), context);
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text(BaseUri + key), out var value);
        _ = value[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    public async Task Output_JsonNodeOutputMethod_AppliesToThePrincipalResult()
    {
        var result = Run(
            "<xsl:output method=\"json\" json-node-output-method=\"text\"/>"
                + $"<xsl:template match=\"/\">{Content}</xsl:template>",
            string.Empty
        );

        await Assert.That(result).IsEqualTo("\"x\"");
    }

    [Test]
    [Arguments("<xsl:output method=\"json\" json-node-output-method=\"text\"/>", "")]
    [Arguments("<xsl:output method=\"json\"/>", "json-node-output-method=\"text\"")]
    [Arguments("", "method=\"json\" json-node-output-method=\"{'text'}\"")]
    [Arguments("", "method=\"json\" json-node-output-method=\"text\" allow-duplicate-names=\"no\"")]
    public async Task ResultDocument_JsonNodeOutputMethod_Applies(string declaration, string attributes)
    {
        var result = Run(
            declaration
                + $"<xsl:template match=\"/\"><xsl:result-document href=\"o\" {attributes}>{Content}</xsl:result-document></xsl:template>",
            "o"
        );

        await Assert.That(result).IsEqualTo("\"x\"");
    }
}
