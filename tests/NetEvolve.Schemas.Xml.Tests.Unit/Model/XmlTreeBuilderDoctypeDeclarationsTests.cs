namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Subset;

/// <summary>The document tree carries the unparsed entities and the notations of the document type declaration (#731).</summary>
public class XmlTreeBuilderDoctypeDeclarationsTests
{
    private const string Internal =
        "<!DOCTYPE doc ["
        + "<!NOTATION gif SYSTEM \"image/gif\">"
        + "<!NOTATION png PUBLIC \"-//PNG\" \"image/png\">"
        + "<!ENTITY a SYSTEM \"a.gif\" NDATA gif>"
        + "<!ENTITY b PUBLIC \"-//B\" \"b.png\" NDATA png>"
        + "<!ENTITY text \"parsed\">"
        + "]><doc/>";

    private static XmlReaderOptions Options => XmlReaderOptions.Default.WithDtdProcessing(true);

    [Test]
    public async Task Load_InternalSubset_FillsUnparsedEntitiesAndNotationsInDeclarationOrder()
    {
        var tree = XmlDocumentLoader.Load(Internal.AsSpan(), Options);

        await Assert.That(tree.UnparsedEntities.Count).IsEqualTo(2);
        await Assert.That(tree.UnparsedEntities[0].Name).IsEqualTo("a");
        await Assert.That(tree.UnparsedEntities[0].SystemId).IsEqualTo("a.gif");
        await Assert.That(tree.UnparsedEntities[0].PublicId).IsNull();
        await Assert.That(tree.UnparsedEntities[0].NotationName).IsEqualTo("gif");
        await Assert.That(tree.UnparsedEntities[1].Name).IsEqualTo("b");
        await Assert.That(tree.UnparsedEntities[1].PublicId).IsEqualTo("-//B");
        await Assert.That(tree.UnparsedEntities[1].NotationName).IsEqualTo("png");
        await Assert.That(tree.Notations.Count).IsEqualTo(2);
        await Assert.That(tree.Notations[0].Name).IsEqualTo("gif");
        await Assert.That(tree.Notations[0].SystemId).IsEqualTo("image/gif");
        await Assert.That(tree.Notations[1].Name).IsEqualTo("png");
        await Assert.That(tree.Notations[1].PublicId).IsEqualTo("-//PNG");
    }

    [Test]
    public async Task LoadAsync_Stream_FillsUnparsedEntitiesAndNotations()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Internal));

        var tree = await XmlDocumentLoader.LoadAsync(stream, Options);

        await Assert.That(tree.UnparsedEntities.Count).IsEqualTo(2);
        await Assert.That(tree.Notations.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Load_ExternalSubset_FillsUnparsedEntitiesAndNotations()
    {
        var resolver = SubsetHarness.Serving(
            "<!NOTATION gif SYSTEM \"image/gif\"><!ENTITY pic SYSTEM \"pic.gif\" NDATA gif>"
        );
        var options = Options.WithExternalAccess(LoaderHarness.Open(resolver)).WithBaseUri(SubsetHarness.DocumentUri);

        var tree = XmlDocumentLoader.Load("<!DOCTYPE doc SYSTEM \"ext.dtd\"><doc/>".AsSpan(), options);

        await Assert.That(tree.UnparsedEntities.Count).IsEqualTo(1);
        await Assert.That(tree.UnparsedEntities[0].Name).IsEqualTo("pic");
        await Assert.That(tree.UnparsedEntities[0].SystemId).IsEqualTo("pic.gif");
        await Assert.That(tree.UnparsedEntities[0].NotationName).IsEqualTo("gif");
        await Assert.That(tree.Notations.Count).IsEqualTo(1);
        await Assert.That(tree.Notations[0].Name).IsEqualTo("gif");
    }

    [Test]
    public async Task Load_BytesAndSequence_FillUnparsedEntities()
    {
        var bytes = Encoding.UTF8.GetBytes(Internal);

        var fromBytes = XmlDocumentLoader.Load(bytes.AsSpan(), Options);
        var fromSequence = XmlDocumentLoader.Load(new System.Buffers.ReadOnlySequence<byte>(bytes), Options);

        await Assert.That(fromBytes.UnparsedEntities.Count).IsEqualTo(2);
        await Assert.That(fromSequence.UnparsedEntities.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Load_WithoutDoctype_HasNone()
    {
        var tree = XmlDocumentLoader.Load("<doc/>".AsSpan(), Options);

        await Assert.That(tree.UnparsedEntities.Count).IsEqualTo(0);
        await Assert.That(tree.Notations.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Load_DoctypeWithoutDeclarations_HasNone()
    {
        var tree = XmlDocumentLoader.Load("<!DOCTYPE doc><doc/>".AsSpan(), Options);

        await Assert.That(tree.UnparsedEntities.Count).IsEqualTo(0);
        await Assert.That(tree.Notations.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Load_DtdProcessingOff_HasNone()
    {
        var tree = XmlDocumentLoader.Load(Internal.AsSpan(), XmlReaderOptions.Default);

        await Assert.That(tree.UnparsedEntities.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Builder_DoctypeDeclarations_KeepsEntriesAddedByHand()
    {
        using var builder = new XmlTreeBuilder();
        builder.AddNotation(new XmlNotation("manual", "m", null));
        var sink = (IXmlDoctypeDeclarationsSink)(object)builder;

        sink.DoctypeDeclarations(new FakeDeclarations());
        builder.StartDocument(default);
        builder.EndDocument();
        var tree = builder.Complete();

        await Assert.That(tree.Notations.Count).IsEqualTo(2);
        await Assert.That(tree.Notations[0].Name).IsEqualTo("manual");
        await Assert.That(tree.Notations[1].Name).IsEqualTo("n");
    }

    [Test]
    public async Task Builder_DoctypeDeclarations_NullThrows() =>
        await Assert
            .That(() =>
            {
                using var builder = new XmlTreeBuilder();
                ((IXmlDoctypeDeclarationsSink)(object)builder).DoctypeDeclarations(null!);
            })
            .Throws<ArgumentNullException>();

    private sealed class FakeDeclarations : IDtdDeclarations
    {
        public string Name => "fake";

        public string? PublicId => null;

        public string? SystemId => null;

        public bool HasExternalSubset => false;

        public bool HasParameterEntityReferences => false;

        public IReadOnlyDictionary<string, DtdElementDeclaration> Elements { get; } =
            new Dictionary<string, DtdElementDeclaration>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, IReadOnlyList<DtdAttributeDefinition>> AttributeLists { get; } =
            new Dictionary<string, IReadOnlyList<DtdAttributeDefinition>>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, DtdEntityDeclaration> GeneralEntities { get; } =
            new Dictionary<string, DtdEntityDeclaration>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, DtdEntityDeclaration> ParameterEntities { get; } =
            new Dictionary<string, DtdEntityDeclaration>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, XmlNotation> Notations { get; } =
            new Dictionary<string, XmlNotation>(StringComparer.Ordinal) { ["n"] = new XmlNotation("n", "s", null) };
    }
}
