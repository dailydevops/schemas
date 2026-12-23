namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>parameter-document</c> attribute of <c>xsl:output</c> (#2768, XSLT 3.0 section 26.1): a document of serialization parameters
/// that is resolved against the declaring stylesheet module and loaded through the resource resolver; a failure is SEPM0017.
/// </summary>
public class XsltParameterDocumentTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Out = "xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\"";
    private const string BaseUri = "urn:test:out/";
    private const string MainUri = "http://test.invalid/sub/main.xsl";

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static string Parameters(string content) =>
        $"<output:serialization-parameters {Out}>{content}</output:serialization-parameters>";

    private static string Sheet(string declarations, string attributes = "", string content = "<out>a-b</out>") =>
        $"<xsl:stylesheet version=\"3.0\" {Xsl}>{declarations}"
        + $"<xsl:template match=\"/\"><xsl:result-document href=\"o\" {attributes}>{content}</xsl:result-document></xsl:template></xsl:stylesheet>";

    private static string Run(string main, params (string Uri, string Xml)[] files)
    {
        var resolver = new InMemoryResourceResolver().Add(MainUri, Encoding.UTF8.GetBytes(main));
        foreach (var (uri, xml) in files)
        {
            _ = resolver.Add(uri, Encoding.UTF8.GetBytes(xml));
        }

        using var context = new XPathEvaluationContext { ResourceResolver = new Adapter(resolver) };
        return Transform(XdmMap.Empty.Put(Text("stylesheet-location"), XdmSequence.Create(Text(MainUri))), context);
    }

    private static string Transform(XdmMap start, XPathEvaluationContext context)
    {
        var options = start
            .Put(Text("source-node"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("delivery-format"), XdmSequence.Create(Text("serialized")))
            .Put(Text("base-output-uri"), XdmSequence.Create(Text(BaseUri)));
        try
        {
            var result = new XsltStylesheetRunner().Transform(options.ToSequence(), context);
            _ = XdmMap.TryRead(in result, out var map);
            _ = map!.TryGet(Text(BaseUri + "o"), out var value);
            _ = value[0].TryGetString(out var text);
            return text!;
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code + " " + failure.Message;
        }
    }

    [Test]
    public async Task ParameterDocument_IsResolvedAgainstTheDeclaringModule()
    {
        var main = Sheet("<xsl:output parameter-document=\"params.xml\"/>");
        var document = Parameters("<output:omit-xml-declaration value=\"yes\"/>");

        await Assert.That(Run(main, ("http://test.invalid/sub/params.xml", document))).IsEqualTo("<out>a-b</out>");
    }

    [Test]
    public async Task ParameterDocument_OfAnIncludedModule_IsResolvedAgainstThatModule()
    {
        var main = Sheet("<xsl:include href=\"../lib/inc.xsl\"/>");
        var included =
            $"<xsl:stylesheet version=\"3.0\" {Xsl}><xsl:output parameter-document=\"params.xml\"/></xsl:stylesheet>";
        var document = Parameters("<output:omit-xml-declaration value=\"yes\"/>");

        await Assert
            .That(
                Run(
                    main,
                    ("http://test.invalid/lib/inc.xsl", included),
                    ("http://test.invalid/lib/params.xml", document)
                )
            )
            .IsEqualTo("<out>a-b</out>");
    }

    [Test]
    public async Task ParameterDocument_IsOverriddenByTheAttributesOfTheDeclaration()
    {
        var main = Sheet("<xsl:output parameter-document=\"params.xml\" omit-xml-declaration=\"no\"/>");
        var document = Parameters("<output:omit-xml-declaration value=\"yes\"/><output:version value=\"1.1\"/>");

        await Assert
            .That(Run(main, ("http://test.invalid/sub/params.xml", document)))
            .StartsWith("<?xml version=\"1.1\"");
    }

    [Test]
    public async Task ParameterDocument_AppliesCharacterMapsAndElementLists()
    {
        var main = Sheet("<xsl:output parameter-document=\"params.xml\"/>", content: "<out><c>a-b</c></out>");
        var document = Parameters(
            "<output:omit-xml-declaration value=\"yes\"/>"
                + "<output:cdata-section-elements value=\"c\"/>"
                + "<output:use-character-maps><output:character-map character=\"-\" map-string=\"(h)\"/></output:use-character-maps>"
        );

        await Assert
            .That(Run(main, ("http://test.invalid/sub/params.xml", document)))
            .IsEqualTo("<out><c><![CDATA[a(h)b]]></c></out>");
    }

    [Test]
    public async Task ParameterDocument_OfANamedOutput_IsSelectedByFormat()
    {
        var main = Sheet("<xsl:output name=\"n\" parameter-document=\"params.xml\"/>", "format=\"n\"");
        var document = Parameters("<output:omit-xml-declaration value=\"yes\"/>");

        await Assert.That(Run(main, ("http://test.invalid/sub/params.xml", document))).IsEqualTo("<out>a-b</out>");
    }

    [Test]
    public async Task ParameterDocument_IsDeniedByDefaultForAStylesheetWithoutAResolver()
    {
        var main = Sheet("<xsl:output parameter-document=\"http://test.invalid/params.xml\"/>");
        using var context = new XPathEvaluationContext();

        await Assert
            .That(Transform(XdmMap.Empty.Put(Text("stylesheet-node"), XdmSequence.Create(Node(main))), context))
            .Contains("SEPM0017");
    }

    [Test]
    public async Task ParameterDocument_ThatCannotBeLoaded_IsSepm0017() =>
        await Assert.That(Run(Sheet("<xsl:output parameter-document=\"missing.xml\"/>"))).Contains("SEPM0017");

    [Test]
    [Arguments("<not-parameters/>")]
    [Arguments(
        "<output:serialization-parameters xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\"><output:indent value=\"maybe\"/></output:serialization-parameters>"
    )]
    [Arguments(
        "<output:serialization-parameters xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\"><output:method value=\"nope\"/></output:serialization-parameters>"
    )]
    [Arguments(
        "<output:serialization-parameters xmlns:output=\"http://www.w3.org/2010/xslt-xquery-serialization\"><output:indent/></output:serialization-parameters>"
    )]
    public async Task ParameterDocument_WithInvalidContent_IsSepm0017(string document) =>
        await Assert
            .That(
                Run(
                    Sheet("<xsl:output parameter-document=\"params.xml\"/>"),
                    ("http://test.invalid/sub/params.xml", document)
                )
            )
            .Contains("SEPM0017");

    [Test]
    public async Task ParameterDocument_WithNotWellFormedXml_IsSepm0017() =>
        await Assert
            .That(
                Run(
                    Sheet("<xsl:output parameter-document=\"params.xml\"/>"),
                    ("http://test.invalid/sub/params.xml", "<output:serialization-parameters")
                )
            )
            .Contains("SEPM0017");

    private sealed class Adapter(IResourceResolver inner) : IXPathResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            inner.Resolve(in request, cancellationToken);
    }
}
