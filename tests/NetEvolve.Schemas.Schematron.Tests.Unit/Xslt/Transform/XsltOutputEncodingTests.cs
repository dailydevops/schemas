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
/// The attributes <c>encoding</c>, <c>normalization-form</c>, and <c>byte-order-mark</c> of <c>xsl:output</c> (#33, XSLT 3.0
/// section 26) for the results of <c>fn:transform</c> with the delivery format <c>serialized</c>. The result is a string, so
/// <c>byte-order-mark</c> has no observable effect.
/// </summary>
public class XsltOutputEncodingTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string BaseUri = "urn:test:out/";

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static string Stylesheet(string body) => $"<xsl:stylesheet version=\"3.0\" {Xsl}>{body}</xsl:stylesheet>";

    private const string Principal = "<xsl:template match=\"/\"><out>caf\u00e9 e\u0301</out></xsl:template>";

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
    public async Task Encoding_IsWrittenAndUnrepresentableCharactersAreReferences() =>
        await Assert
            .That(Run(Stylesheet("<xsl:output encoding=\"US-ASCII\"/>" + Principal), BaseUri))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"US-ASCII\"?><out>caf&#xE9; e&#x301;</out>");

    [Test]
    public async Task NormalizationForm_NormalizesTheResult() =>
        await Assert
            .That(Run(Stylesheet("<xsl:output normalization-form=\"NFC\"/>" + Principal), BaseUri))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><out>caf\u00e9 \u00e9</out>");

    [Test]
    [Arguments("yes")]
    [Arguments("no")]
    public async Task ByteOrderMark_HasNoEffectOnTheString(string value) =>
        await Assert
            .That(Run(Stylesheet($"<xsl:output byte-order-mark=\"{value}\"/>" + Principal), BaseUri))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><out>caf\u00e9 e\u0301</out>");
}
