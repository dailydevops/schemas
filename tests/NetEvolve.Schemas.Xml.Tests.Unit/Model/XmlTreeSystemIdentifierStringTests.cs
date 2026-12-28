namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;

#pragma warning disable CA2234 // The text overloads are under test.
/// <summary>The system identifier of a document is carried as a string, so base URI and document URI do not depend on System.Uri.</summary>
public class XmlTreeSystemIdentifierStringTests
{
    [Test]
    public async Task BaseUriString_LongDataIdentifier_IsKeptAsWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var identifier = "data:text/xml," + new string('a', 70_000);

        var tree = XmlDocumentLoader.Load("<a/>".AsSpan(), null, identifier);

        await Assert.That(tree.Document.BaseUriString).IsEqualTo(identifier);
        await Assert.That(tree.Document.DocumentUriString).IsEqualTo(identifier);
    }

    [Test]
    public async Task BaseUriString_XmlBaseChain_ResolvesAgainstTheIdentifier(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load(
            "<a xml:base='x/'><b xml:base='y.xml'/></a>".AsSpan(),
            null,
            "http://example.test/dir/doc.xml"
        );
        var b = tree.Document.FirstChild.FirstChild;

        await Assert.That(b.BaseUriString).IsEqualTo("http://example.test/dir/x/y.xml");
        await Assert.That(b.BaseUri!.OriginalString).IsEqualTo("http://example.test/dir/x/y.xml");
    }

    [Test]
    [Arguments("HTTP://Example.test/a b/doc.xml")]
    [Arguments("dir/doc.xml")]
    public async Task UriStrings_IdentifierUriAccepts_EqualTheOriginalString(
        string identifier,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = XmlDocumentLoader.Load("<a/>".AsSpan(), null, identifier).Document;

        await Assert.That(document.BaseUriString).IsEqualTo(identifier);
        await Assert.That(document.DocumentUriString).IsEqualTo(identifier);
        await Assert.That(document.BaseUri!.OriginalString).IsEqualTo(identifier);
        await Assert.That(document.DocumentUri!.OriginalString).IsEqualTo(identifier);
    }

    [Test]
    public async Task UriStrings_NoIdentifier_AreNull(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var root = XmlDocumentLoader.Load("<a/>".AsSpan()).Document.FirstChild;

        await Assert.That(root.BaseUriString).IsNull();
        await Assert.That(root.DocumentUriString).IsNull();
    }
}
#pragma warning restore CA2234
