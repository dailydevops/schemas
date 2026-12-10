namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>The system identifier of a document is carried as a string, so base URI and document URI do not depend on System.Uri.</summary>
public class XmlTreeSystemIdentifierStringTests
{
    [Test]
    public async Task BaseUriString_LongDataIdentifier_IsKeptAsWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var identifier = "data:text/xml," + new string('a', 70_000);

        var tree = XmlDocumentLoader.LoadWithSystemId("<a/>".AsSpan(), XmlReaderOptions.Default, identifier);

        await Assert.That(tree.Document.BaseUriString).IsEqualTo(identifier);
        await Assert.That(tree.Document.DocumentUriString).IsEqualTo(identifier);
    }

    [Test]
    public async Task BaseUriString_XmlBaseChain_ResolvesAgainstTheIdentifier(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.LoadWithSystemId(
            "<a xml:base='x/'><b xml:base='y.xml'/></a>".AsSpan(),
            XmlReaderOptions.Default,
            "http://example.test/dir/doc.xml"
        );
        var b = tree.Document.FirstChild.FirstChild;

        await Assert.That(b.BaseUriString).IsEqualTo("http://example.test/dir/x/y.xml");
        await Assert.That(b.BaseUri!.OriginalString).IsEqualTo("http://example.test/dir/x/y.xml");
    }
}
