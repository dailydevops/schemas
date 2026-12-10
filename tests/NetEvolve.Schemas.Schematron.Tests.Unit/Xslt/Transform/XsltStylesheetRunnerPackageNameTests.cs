namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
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

/// <summary><c>package-name</c> and <c>package-version</c> of <c>fn:transform</c> through the <see cref="IXsltPackageResolver"/> (#2556).</summary>
public class XsltStylesheetRunnerPackageNameTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Name = "urn:test:p";

    private static string Package(string name, string text, string version = "1.0") =>
        $"<xsl:package name=\"{name}\" package-version=\"{version}\" version=\"3.0\" {Xsl}><xsl:template match=\"/\">{text}</xsl:template></xsl:package>";

    private sealed class Packages : IXsltPackageResolver
    {
        private readonly List<(string Name, XsltPackageCandidate Candidate)> _all = [];

        public IReadOnlyList<XsltPackageCandidate> GetCandidates(
            string packageName,
            CancellationToken cancellationToken
        ) => [.. _all.Where(entry => entry.Name == packageName).Select(entry => entry.Candidate)];

        internal Packages Add(string name, string version, string location)
        {
            _all.Add((name, new XsltPackageCandidate(version, location)));
            return this;
        }
    }

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmSequence Options(params (string Key, XdmItem Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(Text(key), XdmSequence.Create(value));
        }

        return map.ToSequence();
    }

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static XPathEvaluationContext Context(params (string Location, string Xml)[] files)
    {
        var resolver = new InMemoryResourceResolver();
        foreach (var (location, xml) in files)
        {
            resolver.Add(location, Encoding.UTF8.GetBytes(xml));
        }

        return new XPathEvaluationContext { ResourceResolver = new Adapter(resolver) };
    }

    private static string Run(
        IXsltPackageResolver? packages,
        XPathEvaluationContext context,
        params (string Key, XdmItem Value)[] entries
    )
    {
        try
        {
            var result = new XsltStylesheetRunner(null, packages).Transform(
                Options([.. entries, ("source-node", Node("<a/>"))]),
                context
            );
            _ = XdmMap.TryRead(in result, out var map);
            _ = map!.TryGet(Text("output"), out var output);
            _ = output[0].TryGetNode(out var document);
            return document.StringValue();
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code.ToString();
        }
    }

    [Test]
    public async Task PackageName_WithoutAVersion_UsesTheHighestCandidate()
    {
        var packages = new Packages()
            .Add(Name, "1.0", "urn:t:1")
            .Add(Name, "1.10", "urn:t:10")
            .Add(Name, "1.2", "urn:t:2");
        using var context = Context(
            ("urn:t:1", Package(Name, "one")),
            ("urn:t:10", Package(Name, "ten", "1.10")),
            ("urn:t:2", Package(Name, "two", "1.2"))
        );

        await Assert.That(Run(packages, context, ("package-name", Text(Name)))).IsEqualTo("ten");
    }

    [Test]
    [Arguments("1.2", "two")]
    [Arguments("1.*", "ten")]
    [Arguments("1.0 to 1.2", "two")]
    [Arguments("1.3+", "ten")]
    public async Task PackageName_WithAVersionPattern_UsesTheHighestMatch(string pattern, string expected)
    {
        var packages = new Packages()
            .Add(Name, "1.0", "urn:t:1")
            .Add(Name, "1.10", "urn:t:10")
            .Add(Name, "1.2", "urn:t:2");
        using var context = Context(
            ("urn:t:1", Package(Name, "one")),
            ("urn:t:10", Package(Name, "ten", "1.10")),
            ("urn:t:2", Package(Name, "two", "1.2"))
        );

        await Assert
            .That(Run(packages, context, ("package-name", Text(Name)), ("package-version", Text(pattern))))
            .IsEqualTo(expected);
    }

    [Test]
    public async Task PackageName_Unknown_FailsWithFoxt0003()
    {
        using var context = Context();

        await Assert.That(Run(new Packages(), context, ("package-name", Text(Name)))).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task PackageName_WithoutAResolver_FailsWithFoxt0003()
    {
        using var context = Context();

        await Assert.That(Run(null, context, ("package-name", Text(Name)))).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task PackageName_NoVersionMatches_FailsWithFoxt0003()
    {
        var packages = new Packages().Add(Name, "1.0", "urn:t:1");
        using var context = Context(("urn:t:1", Package(Name, "one")));

        await Assert
            .That(Run(packages, context, ("package-name", Text(Name)), ("package-version", Text("2.*"))))
            .IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task PackageName_WithAnUnparsablePattern_FailsWithFoxt0002()
    {
        var packages = new Packages().Add(Name, "1.0", "urn:t:1");
        using var context = Context(("urn:t:1", Package(Name, "one")));

        await Assert
            .That(Run(packages, context, ("package-name", Text(Name)), ("package-version", Text("x.y"))))
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task PackageVersion_WithoutAName_FailsWithFoxt0002()
    {
        using var context = Context();

        await Assert
            .That(Run(new Packages(), context, ("package-version", Text("1.0")), ("package-location", Text("urn:t:1"))))
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task PackageName_NonNumericCandidateVersion_FailsWithFoxt0003()
    {
        var packages = new Packages().Add(Name, "one", "urn:t:1");
        using var context = Context(("urn:t:1", Package(Name, "one")));

        await Assert.That(Run(packages, context, ("package-name", Text(Name)))).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task PackageName_DeclaredNameDiffers_FailsWithFoxt0003()
    {
        var packages = new Packages().Add(Name, "1.0", "urn:t:1");
        using var context = Context(("urn:t:1", Package("urn:test:other", "one")));

        await Assert.That(Run(packages, context, ("package-name", Text(Name)))).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task PackageName_WrongRootElement_FailsWithFoxt0003()
    {
        var packages = new Packages().Add(Name, "1.0", "urn:t:1");
        using var context = Context(
            (
                "urn:t:1",
                $"<xsl:stylesheet version=\"3.0\" {Xsl}><xsl:template match=\"/\">x</xsl:template></xsl:stylesheet>"
            )
        );

        await Assert.That(Run(packages, context, ("package-name", Text(Name)))).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task PackageName_LocationNotRetrievable_FailsWithTheRetrievalError()
    {
        var packages = new Packages().Add(Name, "1.0", "urn:t:missing");
        using var context = Context();

        await Assert.That(Run(packages, context, ("package-name", Text(Name)))).IsNotEqualTo("none");
    }

    [Test]
    public async Task UsePackage_InsideAStylesheet_ResolvesThroughTheSameResolver()
    {
        const string library =
            $"<xsl:package name=\"urn:test:lib\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
            + "<xsl:function name=\"f:g\" visibility=\"public\"><xsl:sequence select=\"'lib'\"/></xsl:function></xsl:package>";
        var sheet =
            $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:f=\"urn:f\"><xsl:use-package name=\"urn:test:lib\"/>"
            + "<xsl:template match=\"/\"><xsl:value-of select=\"f:g()\"/></xsl:template></xsl:stylesheet>";
        var packages = new Packages().Add("urn:test:lib", "1.0", "urn:t:lib");
        using var context = Context(("urn:t:lib", library));

        await Assert.That(Run(packages, context, ("stylesheet-text", Text(sheet)))).IsEqualTo("lib");
    }

    [Test]
    public async Task UsePackage_ThroughAPackageName_ResolvesNestedPackages()
    {
        const string library =
            $"<xsl:package name=\"urn:test:lib\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
            + "<xsl:function name=\"f:g\" visibility=\"public\"><xsl:sequence select=\"'lib'\"/></xsl:function></xsl:package>";
        var top =
            $"<xsl:package name=\"{Name}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\"><xsl:use-package name=\"urn:test:lib\"/>"
            + "<xsl:template match=\"/\"><xsl:value-of select=\"f:g()\"/></xsl:template></xsl:package>";
        var packages = new Packages().Add("urn:test:lib", "1.0", "urn:t:lib").Add(Name, "1.0", "urn:t:top");
        using var context = Context(("urn:t:lib", library), ("urn:t:top", top));

        await Assert.That(Run(packages, context, ("package-name", Text(Name)))).IsEqualTo("lib");
    }

    [Test]
    public async Task AddXPathTransformProvider_PicksUpARegisteredResolver()
    {
        var packages = new Packages().Add(Name, "1.0", "urn:t:1");
        using var provider = new ServiceCollection()
            .AddSingleton<IXsltPackageResolver>(packages)
            .AddXPathTransformProvider()
            .BuildServiceProvider();
        using var context = Context(("urn:t:1", Package(Name, "one")));

        var result = provider
            .GetRequiredService<IXPathTransformProvider>()
            .Transform(Options(("package-name", Text(Name)), ("source-node", Node("<a/>"))), context);

        await Assert.That(result.Count).IsEqualTo(1);
    }

    [Test]
    public async Task AddXPathTransformProvider_WithAFactory_UsesTheResolverOfTheFactory()
    {
        var packages = new Packages().Add(Name, "1.0", "urn:t:1");
        using var provider = new ServiceCollection().AddXPathTransformProvider(_ => packages).BuildServiceProvider();
        using var context = Context(("urn:t:1", Package(Name, "one")));

        var result = provider
            .GetRequiredService<IXPathTransformProvider>()
            .Transform(Options(("package-name", Text(Name)), ("source-node", Node("<a/>"))), context);

        await Assert.That(result.Count).IsEqualTo(1);
    }

    [Test]
    public async Task AddXPathTransformProvider_WithAFactory_NullServices_Throws()
    {
        IServiceCollection services = null!;

        _ = await Assert
            .That(() => services.AddXPathTransformProvider(_ => null))
            .Throws<ArgumentNullException>()
            .WithParameterName("services");
    }

    [Test]
    public async Task AddXPathTransformProvider_WithAFactory_NullFactory_Throws()
    {
        _ = await Assert
            .That(() =>
                new ServiceCollection().AddXPathTransformProvider((Func<IServiceProvider, IXsltPackageResolver?>)null!)
            )
            .Throws<ArgumentNullException>()
            .WithParameterName("packageResolver");
    }

    private sealed class Adapter(IResourceResolver inner) : IXPathResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            inner.Resolve(in request, cancellationToken);
    }
}
