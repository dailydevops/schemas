namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.General;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader;

/// <summary>The base URI of a node from an external general entity is the URI of the entity (XML 1.0 section 4.2.2).</summary>
public class XmlTreeEntityBaseUriTests
{
    private static XmlNode Load(string content, string entity, out Uri document, string? finalUri = null)
    {
        document = new Uri(GeneralHarness.DocumentUri);
        var options = GeneralHarness.Options(LoaderHarness.Open(GeneralHarness.Serving(entity, finalUri: finalUri)));
        var tree = XmlDocumentLoader.Load(
            GeneralHarness.Doc(GeneralHarness.ExternalE, content).AsSpan(),
            options,
            document
        );

        return tree.Document.FirstChild;
    }

    [Test]
    public async Task BaseUri_NodeInsideAnExternalEntity_IsTheEntityUri(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var root = Load("<a/>&e;<c/>", "<b>y</b>", out var document);
        var a = root.FirstChild;
        var b = a.NextSibling;
        var c = b.NextSibling;
        var entity = new Uri(GeneralHarness.EntityUri);

        await Assert.That(root.BaseUri).IsEqualTo(document);
        await Assert.That(a.BaseUri).IsEqualTo(document);
        await Assert.That(b.BaseUri).IsEqualTo(entity);
        await Assert.That(b.FirstChild.BaseUri).IsEqualTo(entity);
        await Assert.That(c.BaseUri).IsEqualTo(document);
        await Assert.That(b.BaseUriString).IsEqualTo(GeneralHarness.EntityUri);
        await Assert.That(c.BaseUriString).IsEqualTo(GeneralHarness.DocumentUri);
    }

    [Test]
    public async Task BaseUri_XmlBaseInsideTheEntity_ResolvesAgainstTheEntityUri(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var root = Load("&e;", "<b xml:base='sub/'><i/></b>", out _, "http://cdn.example.org/moved/e.ent");
        var b = root.FirstChild;

        await Assert.That(b.BaseUri).IsEqualTo(new Uri("http://cdn.example.org/moved/sub/"));
        await Assert.That(b.FirstChild.BaseUri).IsEqualTo(new Uri("http://cdn.example.org/moved/sub/"));
    }

    [Test]
    public async Task BaseUri_XmlBaseOfTheReferencingElement_DoesNotApplyToTheEntityContent(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var root = Load("<w xml:base='http://other.example.org/x/'>&e;<d/></w>", "<b/>", out _);
        var w = root.FirstChild;

        await Assert.That(w.FirstChild.BaseUri).IsEqualTo(new Uri(GeneralHarness.EntityUri));
        await Assert.That(w.FirstChild.NextSibling.BaseUri).IsEqualTo(new Uri("http://other.example.org/x/"));
    }

    [Test]
    public async Task BaseUri_LoadedFromAStream_IsTheEntityUri(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new Uri(GeneralHarness.DocumentUri);
        var bytes = System.Text.Encoding.UTF8.GetBytes(GeneralHarness.Doc(GeneralHarness.ExternalE, "&e;<c/>"));
        using var stream = new System.IO.MemoryStream(bytes);
        var options = GeneralHarness.Options(LoaderHarness.Open(GeneralHarness.Serving("<b/>")));

        var tree = await XmlDocumentLoader.LoadAsync(stream, options, document, cancellationToken);
        var b = tree.Document.FirstChild.FirstChild;

        await Assert.That(b.BaseUri).IsEqualTo(new Uri(GeneralHarness.EntityUri));
        await Assert.That(b.NextSibling.BaseUri).IsEqualTo(document);
    }
}
