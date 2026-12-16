#pragma warning disable CA1054 // The reference and the base are strings, like the references of the expressions.

namespace NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns;

using System;
using System.Threading;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Values;

public class DocumentReferenceSinkTests
{
    [Test]
    public async Task Item_AString_IsAReferenceWithoutABase(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sink = new DocumentReferenceSink();

        sink.Item(XdmItem.FromString("a.xml"));

        await Assert.That(sink.References).HasSingleItem();
        await Assert.That(sink.References[0].Reference).IsEqualTo("a.xml");
        await Assert.That(sink.References[0].BaseUri).IsNull();
    }

    [Test]
    public async Task Item_ANumber_IsNotAReference(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sink = new DocumentReferenceSink();

        sink.Item(XdmItem.FromInteger(1));
        sink.Text("text".AsSpan());

        await Assert.That(sink.References).IsEmpty();
    }

    [Test]
    public async Task Sink_BuildsNoTree_AndHasNoContent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sink = new DocumentReferenceSink();

        await Assert.That(sink.Kind).IsEqualTo(SequenceSinkKind.Items);
        await Assert.That(() => sink.Content).Throws<InvalidOperationException>();
        await Assert.That(() => sink.BeginTree()).Throws<InvalidOperationException>();
        await Assert.That(() => sink.EndTree(null!)).Throws<InvalidOperationException>();
    }

    [Test]
    [Arguments("sub.xml", "file:///dir/main.xml", "file:///dir/sub.xml")]
    [Arguments("../sub.xml", "file:///dir/main.xml", "file:///sub.xml")]
    [Arguments("https://example.test/a.xml", "file:///dir/main.xml", "https://example.test/a.xml")]
    [Arguments("a\\b.xml", "file:///dir/main.xml", "file:///dir/a%5Cb.xml")]
    [Arguments("sub.xml", null, "sub.xml")]
    [Arguments("sub.xml", "not absolute", "sub.xml")]
    public async Task Resolve_AgainstTheBase_GivesTheAbsoluteUri(
        string reference,
        string? baseUri,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Assert.That(DocumentReferenceSink.Resolve(reference, baseUri)).IsEqualTo(expected);
    }

    [Test]
    public async Task Resolve_NullReference_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Assert.That(() => DocumentReferenceSink.Resolve(null!, null)).Throws<ArgumentNullException>();
    }
}
