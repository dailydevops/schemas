namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Versions;

using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Dtd.External.Loader;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader.LoaderHarness;

/// <summary>The version of one external entity frame and the line ends and characters it applies, at every chunk boundary.</summary>
public class EntityVersionFrameTests
{
    private const string EntityUri = "http://example.org/doc/e.ent";
    private const string Decl10 = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>";
    private const string Decl11 = "<?xml version=\"1.1\" encoding=\"UTF-8\"?>";

    private static ExternalEntityFrame Open(
        string text,
        bool documentIsXml11,
        CancellationToken cancellationToken,
        ResourceKind kind = ResourceKind.ExternalEntity
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var loader = Loader(new RecordingResolver().Add(EntityUri, Utf8(text)));
        loader.DocumentIsXml11 = documentIsXml11;
        var (frame, _) = Load(loader, "e", "e.ent", DocumentUri, cancellationToken, kind);

        return frame!;
    }

    [Test]
    [Arguments("a", true, false)]
    [Arguments(Decl11 + "a", true, true)]
    [Arguments(Decl10 + "a", true, false)]
    [Arguments(Decl10 + "a", false, false)]
    public async Task Frame_Version_IsTheTextDeclarationOr10(
        string text,
        bool documentIsXml11,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var frame = Open(text, documentIsXml11, cancellationToken);

        await Assert.That(frame.IsXml11).IsEqualTo(expected);
    }

    [Test]
    [Arguments("a", true, true)]
    [Arguments("a", false, false)]
    public async Task Frame_OfTheExternalSubset_HasTheVersionOfTheDocument(
        string text,
        bool documentIsXml11,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var frame = Open(text, documentIsXml11, cancellationToken, ResourceKind.ExternalSubset);

        await Assert.That(frame.IsXml11).IsEqualTo(expected);
    }

    [Test]
    public async Task Frame_OfVersion11_InADocumentOfVersion10_IsRejectedWithXml0010(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var loader = Loader(new RecordingResolver().Add(EntityUri, Utf8(Decl11 + "a")));
        loader.DocumentIsXml11 = false;

        var (frame, failure) = Load(loader, "e", "e.ent", DocumentUri, cancellationToken);

        await Assert.That(frame).IsNull();
        await Assert.That(failure.Code!.Alias).IsEqualTo("XML0010");
    }

    [Test]
    public async Task Frame_OfVersion11_ReadsLineEndsAcrossEveryChunkBoundary(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The pairs CR NEL and CR LF straddle the 4096-byte reads for some padding; the text must not depend on it.
        for (var padding = 4040; padding < 4105; padding++)
        {
            var pad = new string('p', padding);
            using var frame = Open(
                Decl11 + pad + "\r\u0085q\r\nr\u0085s\U00002028t\r",
                documentIsXml11: true,
                cancellationToken
            );

            var read = Drain(frame);

            await Assert.That(read.Error).IsNull();
            await Assert.That(read.Text).IsEqualTo(pad + "\nq\nr\ns\nt\n");
        }
    }

    [Test]
    public async Task Frame_OfVersion11_RejectsARestrictedCharacterBehindALaterChunk(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var frame = Open(
            Decl11 + new string('p', 5000) + "\u0085\u007F",
            documentIsXml11: true,
            cancellationToken
        );

        var read = Drain(frame);

        await Assert.That(read.Error!.Alias).IsEqualTo("XML0002");
    }
}
