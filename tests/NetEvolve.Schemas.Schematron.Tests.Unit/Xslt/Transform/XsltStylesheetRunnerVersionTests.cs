namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The XSLT version that <c>fn:transform</c> requests selects the processor (Functions and Operators 4.0 draft, qtspecs f0c99407): the
/// option <c>xslt-version</c>, else the <c>[xsl:]version</c> attribute of the outermost element of the stylesheet or package.
/// </summary>
public class XsltStylesheetRunnerVersionTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string BaseUri = "urn:test:out/";

    // A result document with "select" and the method csv exists under XSLT 4.0 only.
    private const string Csv =
        "<xsl:template match=\"/\"><xsl:result-document href=\"o\" method=\"csv\" select=\"(['a','b'], ['c','d'])\"/></xsl:template>";

    private const string CsvText = "a,b\nc,d\n";

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static XdmItem Version(string value) => XdmItem.FromDecimal(XsdDecimal.Parse(value).Value);

    private static string Stylesheet(string version, string body, string root = "stylesheet") =>
        $"<xsl:{root} version=\"{version}\" {Xsl}>{body}</xsl:{root}>";

    private static string Run(
        string stylesheet,
        XdmItem? version = null,
        string key = BaseUri + "o",
        InMemoryResourceResolver? resolver = null
    )
    {
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), XdmSequence.Create(Node(stylesheet)))
            .Put(Text("source-node"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("delivery-format"), XdmSequence.Create(Text("serialized")))
            .Put(Text("base-output-uri"), XdmSequence.Create(Text(BaseUri)));
        if (version is { } requested)
        {
            options = options.Put(Text("xslt-version"), XdmSequence.Create(requested));
        }

        using var context = new XPathEvaluationContext
        {
            ResourceResolver = resolver is null ? null : new Adapter(resolver),
        };
        try
        {
            var result = new XsltStylesheetRunner().Transform(options.ToSequence(), context);
            _ = XdmMap.TryRead(in result, out var map);
            _ = map!.TryGet(Text(key), out var value);
            _ = value[0].TryGetString(out var text);
            return text!;
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code.ToString();
        }
    }

    [Test]
    [Arguments("4.0")]
    [Arguments("3.1")]
    [Arguments("17.5")]
    public async Task VersionAttribute_Above30_RunsUnderXslt40(string version) =>
        await Assert.That(Run(Stylesheet(version, Csv))).IsEqualTo(CsvText);

    [Test]
    [Arguments("4.0")]
    [Arguments("3.5")]
    public async Task XsltVersionOption_Above30_WinsOverTheAttribute(string version) =>
        await Assert.That(Run(Stylesheet("3.0", Csv), Version(version))).IsEqualTo(CsvText);

    [Test]
    public async Task XsltVersionOption_AsAnInteger4_RunsUnderXslt40() =>
        await Assert.That(Run(Stylesheet("3.0", Csv), XdmItem.FromInteger(4))).IsEqualTo(CsvText);

    [Test]
    [Arguments("3.0")]
    [Arguments("2.0")]
    public async Task XsltVersionOption_UpTo30_KeepsXslt30ForA40Stylesheet(string version) =>
        await Assert.That(Run(Stylesheet("4.0", Csv), Version(version))).IsEqualTo("SESU0013");

    [Test]
    [Arguments("3.0")]
    [Arguments("2.0")]
    [Arguments("next")]
    public async Task VersionAttribute_NotAbove30_KeepsXslt30(string version) =>
        await Assert.That(Run(Stylesheet(version, Csv))).IsEqualTo("SESU0013");

    [Test]
    public async Task XslTransformRoot_WithVersion40_RunsUnderXslt40() =>
        await Assert.That(Run(Stylesheet("4.0", Csv, "transform"))).IsEqualTo(CsvText);

    [Test]
    public async Task PackageRoot_WithVersion40_RunsUnderXslt40() =>
        await Assert
            .That(Run(Stylesheet("4.0", "<xsl:mode visibility=\"public\"/>" + Csv, "package")))
            .IsEqualTo(CsvText);

    [Test]
    public async Task SimplifiedStylesheet_WithVersion40_RunsUnderXslt40() =>
        await Assert
            .That(
                Run(
                    $"<out xsl:version=\"4.0\" {Xsl}><xsl:result-document href=\"o\" method=\"csv\" select=\"['a','b']\"/></out>"
                )
            )
            .IsEqualTo("a,b\n");

    [Test]
    public async Task SimplifiedStylesheet_WithoutVersion_AndOption40_RunsUnderXslt40() =>
        await Assert
            .That(
                Run(
                    $"<out {Xsl}><xsl:result-document href=\"o\" method=\"csv\" select=\"['a','b']\"/></out>",
                    Version("4.0")
                )
            )
            .IsEqualTo("a,b\n");

    [Test]
    public async Task OutputDeclaration_Csv_AppliesUnderXslt40()
    {
        var body =
            "<xsl:output name=\"rows\" method=\"csv\" csv-separator=\";\"/>"
            + "<xsl:template match=\"/\"><xsl:result-document href=\"o\" format=\"rows\" select=\"['a','b']\"/></xsl:template>";

        await Assert.That(Run(Stylesheet("4.0", body))).IsEqualTo("a;b\n");
    }

    [Test]
    [Arguments("4.0", "{\"k\":1}")]
    [Arguments("3.0", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>")]
    public async Task ResultDocument_OfAMapWithoutMethod_DefaultsToJsonUnderXslt40Only(
        string version,
        string expected
    ) =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        version,
                        "<xsl:template match=\"/\"><xsl:result-document href=\"o\" select=\"map{'k':1}\"/></xsl:template>"
                    )
                )
            )
            .IsEqualTo(expected);

    [Test]
    [Arguments("4.0", true)]
    [Arguments("3.0", false)]
    public async Task XhtmlMethod_IndentsByDefaultUnderXslt40Only(string version, bool indented)
    {
        var body =
            "<xsl:output method=\"xhtml\" omit-xml-declaration=\"yes\"/><xsl:template match=\"/\"><html><body><div><p>x</p></div></body></html></xsl:template>";

        var text = Run(Stylesheet(version, body), key: BaseUri);

        await Assert.That(text.Contains("<div>\n", StringComparison.Ordinal)).IsEqualTo(indented);
    }

    [Test]
    public async Task IncludedModule_UnderXslt40_MayBeASimplifiedStylesheet()
    {
        var resolver = new InMemoryResourceResolver().Add(
            "urn:test:mod.xsl",
            Encoding.UTF8.GetBytes(
                $"<out {Xsl}><xsl:result-document href=\"o\" method=\"csv\" select=\"['m']\"/></out>"
            )
        );

        var text = Run(Stylesheet("4.0", "<xsl:include href=\"urn:test:mod.xsl\"/>"), resolver: resolver);

        await Assert.That(text).IsEqualTo("m\n");
    }

    [Test]
    public async Task ItemType_UnderXslt40_IsKnown()
    {
        var body =
            "<xsl:item-type name=\"t:n\" as=\"xs:integer\" xmlns:t=\"urn:t\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/>"
            + "<xsl:template match=\"/\" xmlns:t=\"urn:t\"><xsl:result-document href=\"o\" method=\"text\" select=\"string(1 instance of t:n)\"/></xsl:template>";

        await Assert.That(Run(Stylesheet("4.0", body))).IsEqualTo("true");
    }

    [Test]
    [Arguments("fixed-namespaces=\"p=urn:p\"")]
    [Arguments("_fixed-namespaces=\"p={'urn:p'}\"")]
    public async Task FixedNamespaces_OnThePrincipalRoot_BindThePrefix(string attribute)
    {
        var stylesheet =
            $"<xsl:stylesheet version=\"4.0\" {Xsl} {attribute}><xsl:template match=\"/\"><xsl:result-document href=\"o\" method=\"text\" select=\"namespace-uri-from-QName(xs:QName('p:x'))\"/></xsl:template></xsl:stylesheet>";

        await Assert.That(Run(stylesheet)).IsEqualTo("urn:p");
    }

    [Test]
    public async Task UsedPackage_UnderXslt40_CallsItsFunction()
    {
        var package =
            $"<xsl:package name=\"urn:pkg\" version=\"4.0\" package-version=\"1.0\" {Xsl} xmlns:m=\"urn:m\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
            + "<xsl:function name=\"m:f\" visibility=\"public\" as=\"xs:boolean\"><xsl:sequence select=\"1 instance of xs:integer\"/></xsl:function>"
            + "</xsl:package>";
        var resolver = new InMemoryResourceResolver().Add("urn:test:pkg.xsl", Encoding.UTF8.GetBytes(package));
        var body =
            "<xsl:use-package name=\"urn:pkg\"><xsl:package-location href=\"urn:test:pkg.xsl\"/></xsl:use-package>"
            + "<xsl:template match=\"/\" xmlns:m=\"urn:m\"><xsl:result-document href=\"o\" method=\"text\" select=\"string(m:f())\"/></xsl:template>";

        await Assert.That(Run(Stylesheet("4.0", body), resolver: resolver)).IsEqualTo("true");
    }

    [Test]
    public async Task Version40_ReadsAResourceThroughTheResolverOfTheHost()
    {
        var resolver = new InMemoryResourceResolver().Add("urn:test:data.txt", Encoding.UTF8.GetBytes("data"));
        var body =
            "<xsl:template match=\"/\"><xsl:result-document href=\"o\" method=\"text\" select=\"unparsed-text('urn:test:data.txt')\"/></xsl:template>";

        await Assert.That(Run(Stylesheet("4.0", body), resolver: resolver)).IsEqualTo("data");
    }

    [Test]
    public async Task Version40_DoesNotOpenAnyResourceWithoutAResolver()
    {
        var text = Run(
            Stylesheet(
                "4.0",
                "<xsl:template match=\"/\"><xsl:result-document href=\"o\" method=\"text\" select=\"unparsed-text('urn:test:data.txt')\"/></xsl:template>"
            )
        );

        await Assert.That(text).IsEqualTo("FOXT0003");
    }

    private sealed class Adapter(NetEvolve.Schemas.Resources.IResourceResolver inner) : IXPathResourceResolver
    {
        public NetEvolve.Schemas.Resources.ResourceResult Resolve(
            in NetEvolve.Schemas.Resources.ResourceRequest request,
            System.Threading.CancellationToken cancellationToken
        ) => inner.Resolve(in request, cancellationToken);
    }
}
