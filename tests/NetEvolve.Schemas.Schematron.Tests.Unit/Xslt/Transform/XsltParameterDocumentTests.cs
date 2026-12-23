namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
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

    [Test]
    public async Task ParameterDocument_AppliesTheValueParameters()
    {
        var main = Sheet("<xsl:output parameter-document=\"params.xml\"/>");
        var document = Parameters(
            "<output:method value=\" xml \"/><output:indent value=\"no\"/><output:omit-xml-declaration value=\"false\"/>"
                + "<output:version value=\"1.0\"/><output:standalone value=\"yes\"/>"
                + "<output:doctype-system value=\"out.dtd\"/><output:doctype-public value=\"-//T//EN\"/>"
                + "<output:item-separator value=\"|\"/><output:encoding value=\"UTF-8\"/>"
        );

        var result = Run(main, ("http://test.invalid/sub/params.xml", document));

        await Assert.That(result).StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        await Assert.That(result).Contains("<!DOCTYPE out PUBLIC \"-//T//EN\" \"out.dtd\">");
    }

    [Test]
    [Arguments("1")]
    [Arguments("true")]
    public async Task ParameterDocument_AcceptsTheBooleanForms(string yes) =>
        await Assert
            .That(
                Run(
                    Sheet("<xsl:output parameter-document=\"params.xml\"/>"),
                    (
                        "http://test.invalid/sub/params.xml",
                        Parameters($"<output:omit-xml-declaration value=\"{yes}\"/><output:indent value=\"0\"/>")
                    )
                )
            )
            .IsEqualTo("<out>a-b</out>");

    [Test]
    public async Task ParameterDocument_ElementListsResolvePrefixesAndAreMergedWithTheAttributes()
    {
        var main = Sheet(
            "<xsl:output xmlns:p=\"urn:p\" parameter-document=\"params.xml\" cdata-section-elements=\"d\" omit-xml-declaration=\"yes\"/>",
            content: "<out xmlns:p=\"urn:p\"><c>1</c><d>2</d><p:e>3</p:e></out>"
        );
        var document = Parameters(
            "<output:cdata-section-elements xmlns:p=\"urn:p\" value=\"c p:e Q{urn:p}f\"/>"
                + "<output:suppress-indentation value=\"c\"/><output:indent value=\"yes\"/>"
        );

        await Assert
            .That(Run(main, ("http://test.invalid/sub/params.xml", document)))
            .Contains("<c><![CDATA[1]]></c>")
            .And.Contains("<d><![CDATA[2]]></d>")
            .And.Contains("<![CDATA[3]]>");
    }

    [Test]
    public async Task ParameterDocument_CharacterMapsAreSupplementedByTheDeclaration()
    {
        const string map =
            "<xsl:character-map name=\"m\"><xsl:output-character character=\"-\" string=\"[x]\"/></xsl:character-map>";
        var main = Sheet(
            map
                + "<xsl:output parameter-document=\"params.xml\" use-character-maps=\"m\" omit-xml-declaration=\"yes\"/>",
            content: "<out>a-b*c</out>"
        );
        var document = Parameters(
            "<output:use-character-maps><output:character-map character=\"-\" map-string=\"(h)\"/>"
                + "<output:character-map character=\"*\" map-string=\"(s)\"/><other/><output:character-map character=\"?\"/>"
                + "</output:use-character-maps>"
        );

        await Assert
            .That(Run(main, ("http://test.invalid/sub/params.xml", document)))
            .IsEqualTo("<out>a[x]b(s)c</out>");
    }

    [Test]
    public async Task ParameterDocument_SeveralDeclarationsOverlayInOrder()
    {
        var main = Sheet("<xsl:output parameter-document=\"a.xml\"/><xsl:output parameter-document=\"b.xml\"/>");

        await Assert
            .That(
                Run(
                    main,
                    ("http://test.invalid/sub/a.xml", Parameters("<output:omit-xml-declaration value=\"yes\"/>")),
                    ("http://test.invalid/sub/b.xml", Parameters("<output:indent value=\"no\"/><unknown/>"))
                )
            )
            .IsEqualTo("<out>a-b</out>");
    }

    [Test]
    public async Task ParameterDocument_IgnoresTextAndForeignElementsBeforeTheRoot()
    {
        var document = "<!-- c -->" + Parameters("text<output:indent value=\"yes\"/><output:unsupported value=\"x\"/>");

        await Assert
            .That(
                Run(
                    Sheet("<xsl:output parameter-document=\"params.xml\" omit-xml-declaration=\"yes\"/>"),
                    ("http://test.invalid/sub/params.xml", document)
                )
            )
            .IsEqualTo("<out>a-b</out>");
    }

    [Test]
    public async Task TryRead_WithoutALoader_ReportsSepm0017(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var problems = new List<SchematronProblem>();
        var sink = new Sink(problems);
        var declaration = new XsltModuleDeclaration(
            new XPathNode(
                XmlDocumentLoader.Load($"<xsl:output {Xsl} parameter-document=\"p.xml\"/>".AsSpan()).Document.FirstChild
            ),
            null,
            1
        );

        var ok = XsltOutputDefinitions.TryRead([declaration], sink, null, cancellationToken, out _);

        await Assert.That(ok).IsFalse();
        await Assert.That(problems.Count).IsEqualTo(1);
        await Assert.That(problems[0].Constraint).IsEqualTo("SEPM0017");
    }

    [Test]
    public async Task TryRead_ACancelledToken_Throws()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        _ = await Assert
            .That(() => XsltOutputDefinitions.TryRead([], new Sink([]), null, source.Token, out _))
            .Throws<OperationCanceledException>();
    }

    private sealed class Sink(List<SchematronProblem> items) : IProblemSink
    {
        public void Add(in SchematronProblem problem) => items.Add(problem);
    }

    [Test]
    public async Task ParameterDocument_SkipsWhatIsNoParameterItReads()
    {
        var main = Sheet("<xsl:output parameter-document=\"params.xml\"/>", content: "<out><c>a-b</c></out>");
        var document =
            "<!-- leading -->"
            + Parameters(
                "<?pi x?><other/><x:y xmlns:x=\"urn:x\"/><output:unknown value=\"x\"/>"
                    + "<output:method value=\"xml\"/><output:indent value=\" no \"/>"
                    + "<output:omit-xml-declaration value=\"1\"/><output:item-separator value=\" \"/>"
                    + "<output:standalone value=\"omit\"/><output:doctype-public value=\"-//p\"/>"
                    + "<output:doctype-system value=\"s.dtd\"/><output:suppress-indentation value=\"c\"/>"
                    + "<output:cdata-section-elements value=\"\"/>"
                    + "<output:use-character-maps><!-- c --><other/><output:other/>"
                    + "<output:character-map map-string=\"x\"/><output:character-map character=\"b\"/>"
                    + "</output:use-character-maps>"
            );

        await Assert
            .That(Run(main, ("http://test.invalid/sub/params.xml", document)))
            .IsEqualTo("<!DOCTYPE out PUBLIC \"-//p\" \"s.dtd\"><out><c>a-b</c></out>");
    }

    [Test]
    public async Task ParameterDocument_IsMergedWithTheListsAndMapsOfTheDeclaration()
    {
        var main = Sheet(
            "<xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"(a)\"/></xsl:character-map>"
                + "<xsl:output parameter-document=\"params.xml\" use-character-maps=\"m\" cdata-section-elements=\"d\"/>",
            content: "<out><c>a-b</c><d>a-b</d></out>"
        );
        var document = Parameters(
            "<output:omit-xml-declaration value=\"yes\"/><output:cdata-section-elements value=\"c\"/>"
                + "<output:use-character-maps><output:character-map character=\"-\" map-string=\"(h)\"/></output:use-character-maps>"
        );

        await Assert
            .That(Run(main, ("http://test.invalid/sub/params.xml", document)))
            .IsEqualTo("<out><c><![CDATA[(a)(h)b]]></c><d><![CDATA[(a)(h)b]]></d></out>");
    }

    private sealed class Adapter(IResourceResolver inner) : IXPathResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            inner.Resolve(in request, cancellationToken);
    }
}
