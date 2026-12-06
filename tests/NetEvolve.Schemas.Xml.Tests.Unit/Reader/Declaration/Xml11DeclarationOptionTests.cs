namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Declaration;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;

public class Xml11DeclarationOptionTests
{
    private const string Document = "<?xml version=\"1.1\"?><a/>";

    [Test]
    public async Task Pipeline_ByDefault_RejectsVersion11(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(XmlReaderOptions.Default)).IsEqualTo("XML0010");
    }

    [Test]
    public async Task Pipeline_WithTheOption_ReadsVersion11Characters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(XmlReaderOptions.Default.WithXml11Processing(true))).IsNull();
    }

    [Test]
    public async Task Pipeline_WithTheOption_ReadsVersion11Bytes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Code(XmlReaderOptions.Default.WithXml11Processing(true), Encoding.UTF8.GetBytes(Document)))
            .IsNull();
    }

    [Test]
    public async Task Pipeline_WithTheOption_StillRejectsOtherVersions(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Code(XmlReaderOptions.Default.WithXml11Processing(true), "<?xml version=\"1.7\"?><a/>"))
            .IsEqualTo("XML0010");
    }

    [Test]
    public async Task Options_Default_HaveXml11ProcessingOff(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(XmlReaderOptions.Default.Xml11Processing).IsFalse();
        await Assert.That(XmlReaderOptions.Default.WithXml11Processing(true).Xml11Processing).IsTrue();
    }

    [Test]
    [Arguments("<a/>", "1.0")]
    [Arguments("<?xml version=\"1.0\"?><a/>", "1.0")]
    [Arguments("<?xml version=\"1.1\"?><a/>", "1.1")]
    public async Task Tree_Version_IsTheDeclaredVersion(
        string xml,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load(xml.AsSpan(), XmlReaderOptions.Default.WithXml11Processing(true));

        await Assert.That(tree.Version).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<a/>", "1.0")]
    [Arguments("<?xml version=\"1.1\"?><a/>", "1.1")]
    public async Task PullReader_Version_IsTheDeclaredVersionAtStartDocument(
        string xml,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPullReader.Create(xml, XmlReaderOptions.Default.WithXml11Processing(true));

        await Assert.That(await reader.ReadAsync(cancellationToken)).IsTrue();
        await Assert.That(reader.EventKind).IsEqualTo(XmlEventKind.StartDocument);
        await Assert.That(reader.Version).IsEqualTo(expected);
    }

    [Test]
    public async Task Tree_ImplementerWithoutAnOverride_ReportsVersion10(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(new FakeXmlTree().Version).IsEqualTo("1.0");
    }

    [Test]
    [Arguments("", "1.0")]
    [Arguments("1.0", "1.0")]
    [Arguments("1.1", "1.1")]
    [Arguments("1.7", "1.7")]
    public async Task Builder_StartDocument_KeepsTheDeclaredVersion(
        string version,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var builder = new XmlTreeBuilder();
        builder.StartDocument(new XmlDeclaration(version.AsSpan(), default, null));
        builder.EndDocument();

        await Assert.That(builder.Complete().Version).IsEqualTo(expected);
    }

    [Test]
    public async Task PullReader_Version_IsEmptyOutsideTheStartDocumentEvent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = XmlPullReader.Create(Document, XmlReaderOptions.Default.WithXml11Processing(true));

        await Assert.That(reader.Version).IsEmpty();
        await Assert.That(await reader.ReadAsync(cancellationToken)).IsTrue();
        await Assert.That(await reader.ReadAsync(cancellationToken)).IsTrue();
        await Assert.That(reader.EventKind).IsNotEqualTo(XmlEventKind.StartDocument);
        await Assert.That(reader.Version).IsEmpty();
    }

    private static string? Code(XmlReaderOptions options, ReadOnlySpan<char> text = default)
    {
        try
        {
            _ = XmlDocumentLoader.Load(text.IsEmpty ? Document.AsSpan() : text, options);
            return null;
        }
        catch (XmlParseException exception)
        {
            return exception.Diagnostic?.Code.Alias;
        }
    }

    private static string? Code(XmlReaderOptions options, byte[] bytes)
    {
        try
        {
            _ = XmlDocumentLoader.Load(bytes.AsSpan(), options);
            return null;
        }
        catch (XmlParseException exception)
        {
            return exception.Diagnostic?.Code.Alias;
        }
    }
}
