namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Text;
using System.Threading;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Pipeline;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Text.NameTable;

public class SubordinateDocumentsTests
{
    private static SubordinateDocuments Create(
        InMemoryResourceResolver resolver,
        ValidationLimits? limits = null,
        Func<XmlDocumentTree, XmlDocumentTree>? filter = null,
        CancellationToken cancellationToken = default
    ) =>
        new(
            resolver,
            limits ?? ValidationLimits.Default,
            new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames),
            filter,
            cancellationToken
        );

    private static InMemoryResourceResolver With(string uri, string xml) =>
        new InMemoryResourceResolver().Add(uri, Encoding.UTF8.GetBytes(xml));

    [Test]
    public async Task TryLoad_AKnownDocument_GivesItsDocumentNode_AndKeepsIt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var documents = Create(With("file:///a.xml", "<a/>"), cancellationToken: cancellationToken);

        var first = documents.TryLoad("file:///a.xml", out var root, out _);
        var second = documents.TryLoad("file:///a.xml", out var again, out _);

        await Assert.That(first).IsTrue();
        await Assert.That(second).IsTrue();
        await Assert.That(root.Kind).IsEqualTo(XmlNodeKind.Document);
        await Assert.That(again).IsEqualTo(root);
    }

    private sealed class NoSystemIdResolver : IResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            ResourceResult.Found(Encoding.UTF8.GetBytes("<a/>"));
    }

    private sealed class RedirectingResolver : IResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            ResourceResult.Found(Encoding.UTF8.GetBytes("<a/>"), "file:///data/final.xml");
    }

    [Test]
    public async Task TryLoad_AResultWithSystemId_UsesTheReportedIdAsBase(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var documents = new SubordinateDocuments(
            new RedirectingResolver(),
            ValidationLimits.Default,
            new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames),
            null,
            cancellationToken
        );

        var loaded = documents.TryLoad("file:///data/requested.xml", out var root, out _);

        await Assert.That(loaded).IsTrue();
        await Assert.That(root.BaseUri?.OriginalString).IsEqualTo("file:///data/final.xml");
    }

    [Test]
    [Arguments("file:///data/a.xml")]
    public async Task TryLoad_AResultWithoutSystemId_UsesTheRequestedIdAsBase(
        string systemId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var documents = new SubordinateDocuments(
            new NoSystemIdResolver(),
            ValidationLimits.Default,
            new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames),
            null,
            cancellationToken
        );

        var loaded = documents.TryLoad(systemId, out var root, out _);

        await Assert.That(loaded).IsTrue();
        await Assert.That(root.BaseUri?.OriginalString).IsEqualTo(systemId);
    }

    [Test]
    public async Task TryLoad_AMissingDocument_IsAProblemWithTheCodeOfTheLoader(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var documents = Create(new InMemoryResourceResolver(), cancellationToken: cancellationToken);

        var loaded = documents.TryLoad("file:///none.xml", out _, out var problem);

        await Assert.That(loaded).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(CoreDiagnosticCodes.ResourceNotFound);
        await Assert.That(problem.Message).Contains("file:///none.xml");
    }

    [Test]
    public async Task TryLoad_ADocumentAboveTheSizeLimit_IsAProblem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var documents = Create(
            With("file:///big.xml", "<a>text</a>"),
            ValidationLimits.Default.WithMaxResourceSize(4),
            cancellationToken: cancellationToken
        );

        var loaded = documents.TryLoad("file:///big.xml", out _, out var problem);

        await Assert.That(loaded).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(CoreDiagnosticCodes.ResourceSizeLimitExceeded);
    }

    [Test]
    public async Task TryLoad_AMalformedDocument_IsAProblemInThatDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var documents = Create(With("file:///bad.xml", "<a>"), cancellationToken: cancellationToken);

        var loaded = documents.TryLoad("file:///bad.xml", out _, out var problem);

        await Assert.That(loaded).IsFalse();
        await Assert.That(problem.Location.Source).IsEqualTo("file:///bad.xml");
    }

    [Test]
    public async Task TryLoad_WithAFilter_GivesTheFilteredTree(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var calls = 0;
        var documents = Create(With("file:///a.xml", "<a/>"), cancellationToken: cancellationToken, filter: tree =>
        {
            calls++;
            return tree;
        });

        _ = documents.TryLoad("file:///a.xml", out _, out _);
        _ = documents.TryLoad("file:///a.xml", out _, out _);

        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    public async Task TryLoad_NullSystemId_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Assert
            .That(() =>
                Create(new InMemoryResourceResolver(), cancellationToken: cancellationToken)
                    .TryLoad(null!, out _, out _)
            )
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Create_NullArguments_Throw(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var names = new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames);

        await Assert
            .That(() => new SubordinateDocuments(null!, ValidationLimits.Default, names, null, default))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() => new SubordinateDocuments(new InMemoryResourceResolver(), null!, names, null, default))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() =>
                new SubordinateDocuments(new InMemoryResourceResolver(), ValidationLimits.Default, null!, null, default)
            )
            .Throws<ArgumentNullException>();
    }
}
