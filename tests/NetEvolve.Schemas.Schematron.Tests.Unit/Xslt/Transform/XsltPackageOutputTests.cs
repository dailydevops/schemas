namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Collections.Generic;
using System.Linq;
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
/// The <c>xsl:output</c> and <c>xsl:character-map</c> declarations of a package that is used with <c>xsl:use-package</c> (#2767, XSLT 3.0
/// sections 3.5 and 26): inside a template of a used package the definitions of that package apply.
/// </summary>
public class XsltPackageOutputTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string BaseUri = "urn:test:out/";
    private const string Lib = "urn:test:lib";

    private sealed class Packages : IXsltPackageResolver
    {
        public IReadOnlyList<XsltPackageCandidate> GetCandidates(string packageName, CancellationToken token) =>
            packageName == Lib ? [new XsltPackageCandidate("1.0", "urn:t:lib")] : [];
    }

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static string Library(string declarations, string content = "<out>a-b</out>", string attributes = "") =>
        $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl}>{declarations}"
        + $"<xsl:template name=\"t\" visibility=\"public\"><xsl:result-document href=\"lib\" {attributes}>{content}</xsl:result-document></xsl:template></xsl:package>";

    private static string Principal(string declarations, string attributes = "") =>
        $"<xsl:stylesheet version=\"3.0\" {Xsl}><xsl:use-package name=\"{Lib}\"/>{declarations}"
        + $"<xsl:template match=\"/\"><xsl:call-template name=\"t\"/><xsl:result-document href=\"main\" {attributes}><out>a-b</out></xsl:result-document></xsl:template></xsl:stylesheet>";

    private static string Run(string library, string main, string key)
    {
        var resolver = new InMemoryResourceResolver().Add("urn:t:lib", Encoding.UTF8.GetBytes(library));
        using var context = new XPathEvaluationContext { ResourceResolver = new Adapter(resolver) };
        var options = XdmMap
            .Empty.Put(Text("stylesheet-text"), XdmSequence.Create(Text(main)))
            .Put(Text("source-node"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("delivery-format"), XdmSequence.Create(Text("serialized")))
            .Put(Text("base-output-uri"), XdmSequence.Create(Text(BaseUri)));
        try
        {
            var result = new XsltStylesheetRunner(null, new Packages()).Transform(options.ToSequence(), context);
            _ = XdmMap.TryRead(in result, out var map);
            _ = map!.TryGet(Text(BaseUri + key), out var value);
            _ = value[0].TryGetString(out var text);
            return text!;
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code + " " + failure.Message;
        }
    }

    [Test]
    public async Task ResultDocument_InAPackageTemplate_UsesTheOutputOfThePackage()
    {
        var library = Library("<xsl:output omit-xml-declaration=\"yes\"/>");
        var main = Principal("<xsl:output omit-xml-declaration=\"no\"/>");

        await Assert.That(Run(library, main, "lib")).IsEqualTo("<out>a-b</out>");
        await Assert.That(Run(library, main, "main")).StartsWith("<?xml");
    }

    [Test]
    public async Task ResultDocument_InTheUsingPackage_IgnoresTheOutputOfTheUsedPackage()
    {
        var library = Library("<xsl:output omit-xml-declaration=\"yes\"/>");
        var main = Principal(string.Empty);

        await Assert.That(Run(library, main, "main")).StartsWith("<?xml");
    }

    [Test]
    public async Task ResultDocument_InAPackageWithoutAnOutput_UsesTheDefaultNotTheOneOfTheUsingPackage()
    {
        var library = Library(string.Empty);
        var main = Principal("<xsl:output omit-xml-declaration=\"yes\"/>");

        await Assert.That(Run(library, main, "lib")).StartsWith("<?xml");
        await Assert.That(Run(library, main, "main")).IsEqualTo("<out>a-b</out>");
    }

    [Test]
    public async Task CharacterMap_OfAPackage_AppliesInsideThePackage()
    {
        const string map =
            "<xsl:character-map name=\"m\"><xsl:output-character character=\"-\" string=\"(h)\"/></xsl:character-map>";
        var library = Library(map + "<xsl:output omit-xml-declaration=\"yes\" use-character-maps=\"m\"/>");
        var main = Principal("<xsl:output omit-xml-declaration=\"yes\"/>");

        await Assert.That(Run(library, main, "lib")).IsEqualTo("<out>a(h)b</out>");
        await Assert.That(Run(library, main, "main")).IsEqualTo("<out>a-b</out>");
    }

    [Test]
    public async Task CharacterMap_OfTheUsingPackage_IsNotVisibleInThePackage()
    {
        const string map =
            "<xsl:character-map name=\"m\"><xsl:output-character character=\"-\" string=\"(h)\"/></xsl:character-map>";
        var library = Library(string.Empty, attributes: "use-character-maps=\"m\"");
        var main = Principal(map);

        await Assert.That(Run(library, main, "lib")).Contains("XTSE1590");
    }

    [Test]
    public async Task Format_NamedOutputOfAPackage_IsSelectedInsideThePackage()
    {
        var library = Library("<xsl:output name=\"n\" omit-xml-declaration=\"yes\"/>", attributes: "format=\"n\"");
        var main = Principal(string.Empty);

        await Assert.That(Run(library, main, "lib")).IsEqualTo("<out>a-b</out>");
    }

    [Test]
    public async Task Format_NamedOutputOfTheUsingPackage_IsUnknownInsideThePackage()
    {
        var library = Library(string.Empty, attributes: "format=\"n\"");
        var main = Principal("<xsl:output name=\"n\" omit-xml-declaration=\"yes\"/>");

        await Assert.That(Run(library, main, "lib")).Contains("XTDE1460");
    }

    [Test]
    public async Task Output_ConflictingDeclarationsInAPackage_AreXtse1560()
    {
        var library = Library("<xsl:output indent=\"yes\"/><xsl:output indent=\"no\"/>");
        var main = Principal(string.Empty);

        await Assert.That(Run(library, main, "main")).Contains("XTSE1560");
    }

    private sealed class Adapter(IResourceResolver inner) : IXPathResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            inner.Resolve(in request, cancellationToken);
    }
}
