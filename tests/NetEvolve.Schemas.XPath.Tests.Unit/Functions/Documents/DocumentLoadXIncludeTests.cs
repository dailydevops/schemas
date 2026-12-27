namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>Pins the <c>xinclude</c> and <c>trust-external</c> options of a document load (#2986, slice 4).</summary>
public class DocumentLoadXIncludeTests
{
    private const string Ns = "xmlns:xi='http://www.w3.org/2001/XInclude'";
    private const string Root = "http://example.test/root.xml";
    private const string Part = "http://example.test/part.xml";

    private static readonly XPathDocumentLoadOptions Trusted = XPathDocumentLoadOptions
        .Default.WithXInclude(true)
        .WithTrustExternal(true);

    private static string Include(string href, string children = "") =>
        $"<r {Ns}><xi:include href='{href}'>{children}</xi:include></r>";

    private static string Text(Schemas.Xml.Model.XmlDocumentTree? tree) =>
        tree is null ? "<null>" : tree.Document.StringValue;

    private static Schemas.Xml.Model.XmlDocumentTree? Load(
        IXPathResourceResolver resolver,
        XPathDocumentLoadOptions options,
        string uri = Root
    ) => new DocumentPool().GetDocument(resolver, uri, null, uri, XmlReaderOptions.Default, options);

    [Test]
    public async Task XInclude_WithTrustExternal_MergesTheIncludedResource()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, Include("part.xml")).Add(Part, "<p>x</p>");

        var tree = Load(resolver, Trusted);

        await Assert.That(Text(tree)).IsEqualTo("x");
        await Assert.That(resolver.Calls).IsEqualTo(2);
    }

    [Test]
    public async Task XInclude_Off_LeavesTheIncludeElementAndRequestsNothing()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, Include("part.xml")).Add(Part, "<p>x</p>");

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithTrustExternal(true));

        await Assert.That(tree).IsNotNull();
        await Assert.That(Text(tree)).IsEqualTo(string.Empty);
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task XInclude_WithoutTrustExternal_NeverRequestsATarget()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, Include("part.xml")).Add(Part, "<p>x</p>");

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithXInclude(true));

        await Assert.That(tree).IsNull();
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task XInclude_WithoutAnyIncludeElement_LoadsWithoutTrustExternal()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, "<r>plain</r>");

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithXInclude(true));

        await Assert.That(Text(tree)).IsEqualTo("plain");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task XInclude_ASelfInclude_NeedsNoFetchAndNoTrustExternal()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(
            Root,
            $"<r {Ns}><a>v</a><xi:include xpointer='element(/1/1)'/></r>"
        );

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithXInclude(true));

        await Assert.That(tree).IsNotNull();
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task XInclude_ADeniedTarget_FailsTheLoadUnderEveryOptionSet()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, Include("part.xml")).Deny(Part);

        await Assert.That(Load(resolver, Trusted)).IsNull();
        await Assert.That(Load(resolver, Trusted.WithDtdValidation(true))).IsNull();
    }

    [Test]
    public async Task XInclude_ADeniedTargetWithFallback_UsesTheFallback()
    {
        var resolver = new DocumentsHarness.FakeResolver()
            .Add(Root, Include("part.xml", "<xi:fallback>fb</xi:fallback>"))
            .Deny(Part);

        await Assert.That(Text(Load(resolver, Trusted))).IsEqualTo("fb");
    }

    [Test]
    public async Task XInclude_AResolverThatDeniesAll_NeverServesTheRoot()
    {
        var resolver = XPathResourceResolverAdapter.Wrap(DenyAllResourceResolver.Instance)!;

        await Assert.That(Load(resolver, Trusted)).IsNull();
    }

    [Test]
    public async Task XInclude_AnInclusionCycle_FailsTheLoad()
    {
        var resolver = new DocumentsHarness.FakeResolver()
            .Add(Root, Include("part.xml"))
            .Add(Part, Include("root.xml"));

        await Assert.That(Load(resolver, Trusted)).IsNull();
    }

    [Test]
    public async Task XInclude_MoreIncludesThanTheResourceLimit_FailsTheLoad()
    {
        var builder = new StringBuilder($"<r {Ns}>");
        for (var i = 0; i < 40; i++)
        {
            _ = builder.Append("<xi:include href='part.xml'/>");
        }

        var resolver = new DocumentsHarness.FakeResolver()
            .Add(Root, builder.Append("</r>").ToString())
            .Add(Part, "<p/>");

        await Assert.That(Load(resolver, Trusted)).IsNull();
        await Assert.That(resolver.Calls).IsLessThanOrEqualTo(ValidationLimits.Default.MaxExternalResources + 1);
    }

    [Test]
    public async Task XInclude_TheFetchesCountAgainstThePoolRequests()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, Include("part.xml")).Add(Part, "<p/>");
        var pool = new DocumentPool();
        for (var i = 0; i < ValidationLimits.Default.MaxExternalResources - 1; i++)
        {
            _ = pool.TryReserveRequest();
        }

        // One request is left for the root; the include of the root has none.
        var tree = pool.GetDocument(resolver, Root, null, Root, XmlReaderOptions.Default, Trusted);

        await Assert.That(tree).IsNull();
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task XInclude_ATextInclude_IsMerged()
    {
        var resolver = new DocumentsHarness.FakeResolver()
            .Add(Root, $"<r {Ns}><xi:include href='t.txt' parse='text'/></r>")
            .Add("http://example.test/t.txt", "plain");

        await Assert.That(Text(Load(resolver, Trusted))).IsEqualTo("plain");
    }

    [Test]
    public async Task XInclude_AnOptionsAwareResolver_ReceivesTheOptionsForTheTarget()
    {
        var resolver = new Recording();

        var tree = Load(resolver, Trusted);

        await Assert.That(tree).IsNotNull();
        await Assert.That(resolver.Options).Count().IsEqualTo(2);
        await Assert.That(resolver.Options[1]).IsSameReferenceAs(Trusted);
    }

    [Test]
    public async Task XInclude_TheOptionsSeparateThePooledTrees()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, Include("part.xml")).Add(Part, "<p>x</p>");
        var pool = new DocumentPool();

        var merged = pool.GetDocument(resolver, Root, null, Root, XmlReaderOptions.Default, Trusted);
        var plain = pool.GetDocument(resolver, Root, null, Root, XmlReaderOptions.Default);

        await Assert.That(Text(merged)).IsEqualTo("x");
        await Assert.That(Text(plain)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task TrustExternal_Alone_ChangesNothingForAPlainDocument()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Root, "<r>plain</r>");

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithTrustExternal(true));

        await Assert.That(Text(tree)).IsEqualTo("plain");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task TrustExternal_AHostileDtdIsStillReadUnderTheEntityLimits()
    {
        var dtd = "<!DOCTYPE r [<!ENTITY e0 'aaaaaaaaaa'>";
        for (var i = 1; i < 10; i++)
        {
            var refs = string.Concat(new string('x', 10).Replace("x", "&e" + (i - 1) + ";", StringComparison.Ordinal));
            dtd += "<!ENTITY e" + i + " '" + refs + "'>";
        }

        var resolver = new DocumentsHarness.FakeResolver().Add(Root, dtd + "]><r>&e9;</r>");

        var tree = Load(resolver, Trusted.WithDtdValidation(true));

        await Assert.That(tree).IsNull();
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    private sealed class Recording : IXPathOptionsAwareResourceResolver
    {
        public System.Collections.Generic.List<XPathDocumentLoadOptions> Options { get; } = [];

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The plain overload must not be used.");

        public ResourceResult Resolve(
            in ResourceRequest request,
            XPathDocumentLoadOptions options,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Options.Add(options);
            var uri = request.ResolvedUri ?? request.Reference;
            return ResourceResult.Found(
                new UTF8Encoding(false).GetBytes(uri == Root ? Include("part.xml") : "<p/>"),
                uri
            );
        }
    }
}
