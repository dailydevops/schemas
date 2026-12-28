namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>The <c>xml:base</c> value is resolved with RFC 3986, not with <see cref="Uri"/>, so every target gives one result.</summary>
public class XmlTreeXmlBaseResolutionTests
{
    [Test]
    [Arguments("http://h/a/b", "x./y../z", "http://h/a/x./y../z")]
    [Arguments("http://h/a/b", "x/../../../y", "http://h/y")]
    [Arguments("http://h/a/b", "p\\q", "http://h/a/p%5Cq")]
    [Arguments("http://h/a/b", "c d", "http://h/a/c%20d")]
    [Arguments("http://h/a/b", "?q", "http://h/a/b?q")]
    public async Task BaseUri_RelativeXmlBase_IsResolvedWithRfc3986(
        string document,
        string xmlBase,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load($"<e xml:base=\"{xmlBase}\"/>".AsSpan(), null, new Uri(document));

        await Assert.That(tree.Document.FirstChild.BaseUri?.OriginalString).IsEqualTo(expected);
    }

    [Test]
    [Arguments("http://[")]
    [Arguments("http:\\\\h\\p")]
    public async Task BaseUri_AbsoluteXmlBaseUnusableAsUri_HasNoUri(string xmlBase, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load($"<e xml:base=\"{xmlBase}\"/>".AsSpan(), null, new Uri("http://h/a/b"));

        // The Uri view cannot hold the value; it is not replaced by the base of the parent (the string form keeps it as written).
        await Assert.That(tree.Document.FirstChild.BaseUri).IsNull();
    }

    [Test]
    [Arguments("%gg", "http://h/a/%25gg")]
    [Arguments("a%g/b%", "http://h/a/a%25g/b%25")]
    [Arguments("a%41", "http://h/a/a%41")]
    [Arguments("a%4", "http://h/a/a%254")]
    [Arguments("a%4g", "http://h/a/a%254g")]
    public async Task BaseUri_XmlBaseWithAStrayPercentSign_EscapesIt(
        string xmlBase,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load($"<e xml:base=\"{xmlBase}\"/>".AsSpan(), null, new Uri("http://h/a/b"));

        await Assert.That(tree.Document.FirstChild.BaseUri?.OriginalString).IsEqualTo(expected);
    }

    [Test]
    [Arguments("%zz:")]
    public async Task BaseUri_UnusableXmlBase_KeepsTheDocumentBase(string xmlBase, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load($"<e xml:base=\"{xmlBase}\"/>".AsSpan(), null, new Uri("http://h/a/b"));

        await Assert.That(tree.Document.FirstChild.BaseUri?.OriginalString).IsEqualTo("http://h/a/b");
    }

    [Test]
    public async Task BaseUri_RelativeXmlBaseWithoutDocumentUri_HasNoBase(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.Load("<e xml:base=\"x/y\"/>".AsSpan(), null, null);

        await Assert.That(tree.Document.FirstChild.BaseUri).IsNull();
    }
}
