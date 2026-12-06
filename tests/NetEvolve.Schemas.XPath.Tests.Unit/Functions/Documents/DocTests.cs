namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:doc</c> and <c>fn:doc-available</c> reach documents only through the resolver of the evaluation context.</summary>
public class DocTests
{
    private const string A = "http://example.com/dir/a.xml";
    private const string B = "http://example.com/dir/b.xml";
    private const string C = "http://example.com/c";
    private const string Doc = "<r><x id=\"i1\">one</x></r>";

    [Test]
    public async Task Doc_WithoutResolver_RaisesFODC0002AndAvailableIsFalse()
    {
        await Assert.That(DocumentsHarness.Run($"doc('{A}')")).IsEqualTo("error:FODC0002");
        await Assert.That(DocumentsHarness.Run($"doc-available('{A}')")).IsEqualTo("false");
    }

    [Test]
    public async Task Doc_WithTheDenyAllResolver_RaisesFODC0002AndAvailableIsFalse()
    {
        var resolver = XPathResourceResolverAdapter.Wrap(DenyAllResourceResolver.Instance);

        await Assert.That(DocumentsHarness.Run($"doc('{A}')", resolver)).IsEqualTo("error:FODC0002");
        await Assert.That(DocumentsHarness.Run($"doc-available('{A}')", resolver)).IsEqualTo("false");
    }

    [Test]
    public async Task Doc_TwoUrisThatResolveToTheSameAbsoluteUri_ReturnTheIdenticalNodeAndCallTheResolverOnce()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);

        var result = DocumentsHarness.Run(
            "doc('http://example.com/dir/a.xml') is doc('http://example.com/dir/sub/../a.xml')",
            resolver
        );

        await Assert.That(result).IsEqualTo("true");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Doc_WithAPoolFilter_ReturnsTheFilteredTreeAndFiltersEachUriOnce()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        var calls = 0;
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        DocumentPool.For(context).Filter = loaded =>
        {
            calls++;
            return XmlDocumentLoader.Load("<f><y>filtered</y></f>".AsSpan());
        };

        var result = DocumentsHarness.Run(
            "concat(string(doc('"
                + A
                + "')/f/y), '|', count(doc('"
                + A
                + "')/r), '|', doc('"
                + A
                + "') is doc('"
                + A
                + "'))",
            context
        );

        await Assert.That(result).IsEqualTo("filtered|0|true");
        await Assert.That(calls).IsEqualTo(1);
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Doc_TwoDifferentUris_AreTwoNodes()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc).Add("http://example.com/dir/b.xml", Doc);

        var result = DocumentsHarness.Run(
            "doc('http://example.com/dir/a.xml') is doc('http://example.com/dir/b.xml')",
            resolver
        );

        await Assert.That(result).IsEqualTo("false");
        await Assert.That(resolver.Calls).IsEqualTo(2);
    }

    [Test]
    public async Task Doc_LoadsTheDocumentThroughAnXPathDocumentRequest()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);

        var result = DocumentsHarness.Run(
            $"concat(string(doc('{A}')/r/x), '|', string(base-uri(doc('{A}'))))",
            resolver
        );

        await Assert.That(result).IsEqualTo($"one|{A}");
        await Assert.That(resolver.Requests.Count).IsEqualTo(1);
        await Assert.That(resolver.Requests[0]).IsEqualTo((ResourceKind.XPathDocument, A, (string?)null, (string?)A));
    }

    [Test]
    public async Task DocAvailable_ThenDoc_LoadsTheDocumentOnce()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        await Assert.That(DocumentsHarness.Run($"doc-available('{A}')", context)).IsEqualTo("true");
        await Assert.That(DocumentsHarness.Run($"doc('{A}')", context)).IsEqualTo("doc");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Doc_ResolverMissAndDenial_RaiseFODC0002AndAvailableIsFalse()
    {
        var resolver = new DocumentsHarness.FakeResolver().Deny(A);

        await Assert.That(DocumentsHarness.Run($"doc('{A}')", resolver)).IsEqualTo("error:FODC0002");
        await Assert.That(DocumentsHarness.Run($"doc-available('{A}')", resolver)).IsEqualTo("false");
        await Assert
            .That(DocumentsHarness.Run("doc('http://example.com/missing.xml')", resolver))
            .IsEqualTo("error:FODC0002");
        await Assert
            .That(DocumentsHarness.Run("doc-available('http://example.com/missing.xml')", resolver))
            .IsEqualTo("false");
    }

    [Test]
    public async Task Doc_ResourceThatIsNotWellFormed_RaisesFODC0002AndAvailableIsFalse()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, "<r><unclosed></r>");

        await Assert.That(DocumentsHarness.Run($"doc('{A}')", resolver)).IsEqualTo("error:FODC0002");
        await Assert.That(DocumentsHarness.Run($"doc-available('{A}')", resolver)).IsEqualTo("false");
    }

    [Test]
    public async Task Doc_AFailedLoadIsPooledToo_SoTheResolverIsNotCalledAgain()
    {
        var resolver = new DocumentsHarness.FakeResolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        await Assert.That(DocumentsHarness.Run($"doc-available('{A}')", context)).IsEqualTo("false");
        await Assert.That(DocumentsHarness.Run($"doc('{A}')", context)).IsEqualTo("error:FODC0002");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    [Arguments("%gg")]
    [Arguments("a b")]
    [Arguments(":/")]
    [Arguments("http://example.com/dir/a.xml#fragment")]
    public async Task Doc_ReferenceThatIsNoUri_RaisesFODC0005_AlsoForDocAvailableAndWithoutAnyResolverCall(
        string reference
    )
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);

        await Assert.That(DocumentsHarness.Run($"doc('{reference}')", resolver)).IsEqualTo("error:FODC0005");
        await Assert.That(DocumentsHarness.Run($"doc-available('{reference}')", resolver)).IsEqualTo("error:FODC0005");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task Doc_EmptyArgument_GivesTheEmptySequenceAndAvailableIsFalse()
    {
        var resolver = new DocumentsHarness.FakeResolver();

        await Assert.That(DocumentsHarness.Run("count(doc(()))", resolver)).IsEqualTo("0");
        await Assert.That(DocumentsHarness.Run("doc-available(())", resolver)).IsEqualTo("false");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task Doc_RelativeReference_ResolvesAgainstTheStaticBaseUriOfTheFunction()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        var function = new DocFunction(new Uri("http://example.com/dir/"));
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        var first = function.Call(context, [XdmSequence.Create(XdmItem.FromString("a.xml"))]);
        var second = function.Call(context, [XdmSequence.Create(XdmItem.FromString("./x/../a.xml"))]);

        _ = first[0].TryGetNode(out var firstNode);
        _ = second[0].TryGetNode(out var secondNode);
        await Assert.That(firstNode.IsSameNode(secondNode)).IsTrue();
        await Assert.That(resolver.Calls).IsEqualTo(1);
        await Assert
            .That(resolver.Requests[0])
            .IsEqualTo((ResourceKind.XPathDocument, "a.xml", (string?)"http://example.com/dir/", (string?)A));
    }

    [Test]
    public async Task Doc_RelativeReferenceWithoutAStaticBaseUri_RaisesFODC0002WithoutAResolverCall()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add("a.xml", Doc);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };

        await Assert.That(DocumentsHarness.Run("doc('a.xml')", context)).IsEqualTo("error:FODC0002");
        await Assert.That(DocumentsHarness.Run("doc-available('a.xml')", context)).IsEqualTo("false");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task Doc_ASeventeenthResource_ExceedsTheResourceLimitAndRaisesFODC0002()
    {
        var resolver = new DocumentsHarness.FakeResolver();
        for (var i = 0; i < 17; i++)
        {
            _ = resolver.Add($"http://example.com/d{i}.xml", Doc);
        }

        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        for (var i = 0; i < 16; i++)
        {
            await Assert.That(DocumentsHarness.Run($"doc('http://example.com/d{i}.xml')", context)).IsEqualTo("doc");
        }

        await Assert
            .That(DocumentsHarness.Run("doc('http://example.com/d16.xml')", context))
            .IsEqualTo("error:FODC0002");
        await Assert.That(resolver.Calls).IsEqualTo(16);
    }

    [Test]
    public async Task Doc_DocumentTypeDeclaration_NeedsTheExplicitReaderOption()
    {
        const string withDtd = "<!DOCTYPE r [<!ELEMENT r ANY>]><r/>";
        var resolver = new DocumentsHarness.FakeResolver().Add(A, withDtd);
        using var secure = new XPathEvaluationContext { ResourceResolver = resolver };
        using var explicitOption = new XPathEvaluationContext { ResourceResolver = resolver };
        var function = new DocFunction(null, XmlReaderOptions.Default.WithDtdProcessing(true));

        await Assert.That(DocumentsHarness.Run($"doc('{A}')", secure)).IsEqualTo("error:FODC0002");
        await Assert.That(DocumentsHarness.Call(function, explicitOption, A)).IsEqualTo("doc");
    }

    [Test]
    public async Task Pool_LivesAsLongAsTheEvaluationContext_NotAcrossContexts()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        using var one = new XPathEvaluationContext { ResourceResolver = resolver };
        using var two = new XPathEvaluationContext { ResourceResolver = resolver };

        _ = DocumentsHarness.Run($"doc('{A}')", one);
        one.Reset();
        _ = DocumentsHarness.Run($"doc('{A}')", one);
        await Assert.That(resolver.Calls).IsEqualTo(1);

        _ = DocumentsHarness.Run($"doc('{A}')", two);
        await Assert.That(resolver.Calls).IsEqualTo(2);
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Registration_DocAndDocAvailableTakeOneArgumentInEveryVersion(XPathVersion version)
    {
        foreach (var local in new[] { "doc", "doc-available" })
        {
            await Assert.That(DocumentsHarness.TryResolve(local, 1, out _, version)).IsTrue();
            await Assert.That(DocumentsHarness.TryResolve(local, 0, out _, version)).IsFalse();
            await Assert.That(DocumentsHarness.TryResolve(local, 2, out _, version)).IsFalse();
        }
    }

    [Test]
    [Arguments("collection()")]
    [Arguments("collection('http://example.com/c')")]
    [Arguments("collection(())")]
    [Arguments("fn:collection('urn:none')")]
    public async Task Collection_WithoutDeclaredCollectionOrCapableResolver_RaisesFODC0002(string expression)
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(C, Doc);

        await Assert.That(DocumentsHarness.Run(expression, resolver)).IsEqualTo("error:FODC0002");
    }

    [Test]
    [Arguments()]
    [Arguments(C)]
    public async Task UriCollection_WithoutDeclaredCollectionOrCapableResolver_RaisesFODC0002(params string[] arguments)
    {
        using var context = new XPathEvaluationContext { ResourceResolver = new DocumentsHarness.FakeResolver() };

        await Assert.That(UriCollection(context, arguments)).IsEqualTo("error:FODC0002");
    }

    [Test]
    public async Task Collection_WithTheDenyAllResolver_RaisesFODC0002()
    {
        var resolver = XPathResourceResolverAdapter.Wrap(DenyAllResourceResolver.Instance);

        await Assert.That(DocumentsHarness.Run($"collection('{C}')", resolver)).IsEqualTo("error:FODC0002");
    }

    [Test]
    public async Task Collection_DeclaredInTheContext_ReturnsTheMemberDocumentsInOrderWithoutDuplicates()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc).Add(B, "<q/>");
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.AvailableCollections[C] = [A, B, A];

        await Assert.That(DocumentsHarness.Run($"count(collection('{C}'))", context)).IsEqualTo("2");
        await Assert.That(DocumentsHarness.Run($"collection('{C}')[1] is doc('{A}')", context)).IsEqualTo("true");
        await Assert.That(DocumentsHarness.Run($"collection('{C}')[2]/q/name()", context)).IsEqualTo("q");
        await Assert.That(resolver.Calls).IsEqualTo(2);
    }

    [Test]
    public async Task Collection_RelativeReference_ResolvesAgainstTheStaticBaseUriOfTheFunction()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.AvailableCollections[C] = [A];
        var baseUri = new Uri("http://example.com/");
        var argument = XdmSequence.Create(XdmItem.FromString("c"));

        var documents = new CollectionFunction(baseUri).Call(context, [argument]);
        var uris = new UriCollectionFunction(baseUri).Call(context, [argument]);

        await Assert.That(documents.Count).IsEqualTo(1);
        await Assert.That(uris.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Collection_RelativeReference_ResolvesAgainstTheStaticBaseUriOfTheStaticContext()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.AvailableCollections[C] = [A];
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V30)
            .WithBaseUri(new Uri("http://example.com/"))
            .Build();

        var compiled = XPathExpression.TryCompile(
            "(count(collection('c')), count(uri-collection('c')))",
            statics,
            XPathHostRequirements.None
        );

        await Assert.That(compiled.Success).IsTrue();
        var outcome = compiled.Expression!.TryEvaluate(context);
        await Assert.That(outcome.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        await Assert.That(outcome.Value.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Collection_WithoutArgument_UsesTheDefaultCollection()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver, DefaultCollection = C };
        context.AvailableCollections[C] = [A];

        await Assert.That(DocumentsHarness.Run("count(collection())", context)).IsEqualTo("1");
        await Assert.That(DocumentsHarness.Run("count(collection(()))", context)).IsEqualTo("1");
        await Assert.That(UriCollection(context)).IsEqualTo(A);
    }

    [Test]
    public async Task UriCollection_ReturnsTheMemberUrisWithoutLoadingThem()
    {
        var resolver = new DocumentsHarness.FakeResolver();
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.AvailableCollections[C] = [A, B];

        await Assert.That(UriCollection(context, C)).IsEqualTo($"{A}|{B}");
        await Assert.That(resolver.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task Collection_FromACapableResolver_ReturnsTheMembers_AlsoThroughTheAdapter()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        resolver.Collections[C] = [A];

        await Assert.That(DocumentsHarness.Run($"count(collection('{C}'))", resolver)).IsEqualTo("1");
        await Assert
            .That(
                DocumentsHarness.Run(
                    $"count(collection('{C}'))",
                    XPathResourceResolverAdapter.Wrap(new CoreOnly(resolver))
                )
            )
            .IsEqualTo("1");
        await Assert
            .That(resolver.Requests.Any(r => r.Kind == ResourceKind.XPathDocument && r.ResolvedUri == C))
            .IsTrue();
    }

    [Test]
    public async Task Collection_DeclaredInTheContext_WinsOverTheResolver()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc).Add(B, "<q/>");
        resolver.Collections[C] = [B];
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.AvailableCollections[C] = [A];

        await Assert.That(DocumentsHarness.Run($"collection('{C}')/r/name()", context)).IsEqualTo("r");
    }

    [Test]
    public async Task Collection_WithAMemberThatCannotBeLoaded_RaisesFODC0002()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc);
        using var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.AvailableCollections[C] = [A, B];

        await Assert.That(DocumentsHarness.Run($"collection('{C}')", context)).IsEqualTo("error:FODC0002");
    }

    [Test]
    [Arguments("collection('a b')")]
    [Arguments("collection('http://example.com/c#frag')")]
    public async Task Collection_WithAnArgumentThatIsNoUri_RaisesFODC0004(string expression) =>
        await Assert.That(DocumentsHarness.Run(expression)).IsEqualTo("error:FODC0004");

    [Test]
    public async Task UriCollection_WithAnArgumentThatIsNoUri_RaisesFODC0004()
    {
        using var context = new XPathEvaluationContext();

        await Assert.That(UriCollection(context, "a b")).IsEqualTo("error:FODC0004");
    }

    [Test]
    public async Task Collection_ArityAndVersion()
    {
        await Assert.That(DocumentsHarness.TryResolve("collection", 0, out _)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve("collection", 1, out _)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve("uri-collection", 0, out _, XPathVersion.V20)).IsFalse();
        await Assert.That(DocumentsHarness.TryResolve("uri-collection", 0, out _, XPathVersion.V30)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve("uri-collection", 1, out _, XPathVersion.V31)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve("uri-collection", 2, out _, XPathVersion.V31)).IsFalse();
    }

    private static string UriCollection(XPathEvaluationContext context, params string[] arguments) =>
        DocumentsHarness.RunFunction(
            "uri-collection",
            XPathVersion.V30,
            XPathHostRequirements.None,
            context,
            arguments
        );

    /// <summary>A core resolver without the XPath marker, so that the adapter has to forward the collection seam.</summary>
    private sealed class CoreOnly(DocumentsHarness.FakeResolver inner) : ICollectionResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            inner.Resolve(in request, cancellationToken);

        public IReadOnlyList<string>? ResolveCollection(
            in ResourceRequest request,
            CancellationToken cancellationToken
        ) => inner.ResolveCollection(in request, cancellationToken);
    }

    private sealed class NoSystemId : IResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            ResourceResult.Found(System.Text.Encoding.UTF8.GetBytes(Doc));
    }

    [Test]
    public async Task Doc_ResolverWithoutFinalSystemId_UsesTheAbsoluteUriAsDocumentUri()
    {
        var resolver = XPathResourceResolverAdapter.Wrap(new NoSystemId());

        await Assert.That(DocumentsHarness.Run($"document-uri(doc('{A}'))", resolver)).IsEqualTo(A);
    }

    [Test]
    public async Task Collection_WithTwoArguments_IsAnUnknownFunction() =>
        await Assert.That(DocumentsHarness.Run("collection('a', 'b')")).IsEqualTo("error:XPST0017");
}
