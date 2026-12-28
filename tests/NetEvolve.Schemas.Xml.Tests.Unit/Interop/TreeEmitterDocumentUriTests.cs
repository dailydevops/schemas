namespace NetEvolve.Schemas.Xml.Tests.Unit.Interop;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Interop;

/// <summary>The internal document URI seam of the emitter, used by the navigator import (#2702).</summary>
public class TreeEmitterDocumentUriTests
{
    private static XmlTree Emit(string? documentUri)
    {
        using var emitter = new TreeEmitter(null, documentUri);
        emitter.StartDocument(null, null, null);
        emitter.StartElement(string.Empty, "a", string.Empty, default);
        emitter.EndAttributes();
        emitter.StartElement(string.Empty, "b", string.Empty, default);
        emitter.Attribute("xml", "base", "http://www.w3.org/XML/1998/namespace", "sub/");
        emitter.EndAttributes();
        emitter.EndElement(string.Empty, "b", string.Empty);
        emitter.EndElement(string.Empty, "a", string.Empty);
        return emitter.Complete();
    }

    [Test]
    public async Task DocumentUri_IsReportedAsDocumentUriAndBaseUri_OfEveryNode()
    {
        var tree = Emit("http://doc.example/dir/x.xml");
        var a = tree.Document.FirstChild;

        await Assert.That(tree.Document.DocumentUri?.OriginalString).IsEqualTo("http://doc.example/dir/x.xml");
        await Assert.That(a.BaseUri?.OriginalString).IsEqualTo("http://doc.example/dir/x.xml");
        await Assert.That(a.DocumentUri?.OriginalString).IsEqualTo("http://doc.example/dir/x.xml");
    }

    [Test]
    public async Task XmlBase_IsResolvedAgainstTheDocumentUri()
    {
        var tree = Emit("http://doc.example/dir/x.xml");

        await Assert
            .That(tree.Document.FirstChild.FirstChild.BaseUri?.OriginalString)
            .IsEqualTo("http://doc.example/dir/sub/");
    }

    [Test]
    public async Task NoDocumentUri_LeavesBothEmpty()
    {
        var tree = Emit(null);

        await Assert.That(tree.Document.DocumentUri).IsNull();
        await Assert.That(tree.Document.FirstChild.BaseUri).IsNull();
    }

    [Test]
    public async Task ADocumentUriSystemUriRejects_IsKeptAsWritten()
    {
        var tree = Emit("urn:x:[bad");

        await Assert.That(tree.Document.DocumentUriString).IsEqualTo("urn:x:[bad");
    }
}
