namespace NetEvolve.Schemas.Xml.Tests.Unit.Model.Mutation;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;

/// <summary>
/// Evidence for the design proposal of the mutable model (#407): an edit can be expressed as a copy-on-write rewrite with the public API of
/// today (<see cref="XmlTreePump"/> into <see cref="XmlTreeBuilder"/>), and what such an edit costs in semantics: the result is a new tree,
/// the source tree is untouched, no node of the source is a node of the result, and a loaded tree owns a frozen name table, so an edit that
/// introduces a new name cannot share it.
/// </summary>
public class CopyOnWriteFeasibilityTests
{
    private const string Sample = "<a id=\"1\"><b id=\"2\">one</b><!--c--><b>two</b><?pi d?><c x=\"y\"/></a>";

    [Test]
    public async Task ReplacingAnAttributeValue_GivesANewTreeAndLeavesTheSourceAlone(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = XmlDocumentLoader.Load(Sample.AsSpan());
        var before = ImmutableModelTests.Describe(source.Document);

        var edited = Rewrite(source, attribute: "id", replacement: "9");

        await Assert.That(ImmutableModelTests.Describe(source.Document)).IsEqualTo(before);
        await Assert
            .That(ImmutableModelTests.Describe(edited.Document))
            .IsEqualTo("#document[a[@id=9,b[@id=9,one],<c>,b[two],?pi,c[@x=y]]]");
        await Assert.That(edited.TreeId).IsNotEqualTo(source.TreeId);
    }

    [Test]
    public async Task DroppingAnElement_GivesANewTreeWithoutItsSubtree(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = XmlDocumentLoader.Load(Sample.AsSpan());

        var edited = Rewrite(source, dropElement: "b");

        await Assert
            .That(ImmutableModelTests.Describe(edited.Document))
            .IsEqualTo("#document[a[@id=1,<c>,?pi,c[@x=y]]]");
        await Assert.That(ImmutableModelTests.Describe(source.Document)).Contains("b[two]");
    }

    [Test]
    public async Task NodeIdentity_DoesNotSurviveAnEdit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = XmlDocumentLoader.Load(Sample.AsSpan());
        var edited = Rewrite(source, attribute: "id", replacement: "9");

        var sourceRoot = source.Document.FirstChild;
        var editedRoot = edited.Document.FirstChild;

        // The same row index in a different tree is a different node: a held XmlNode of the source never refers into the result.
        await Assert.That(sourceRoot.Index).IsEqualTo(editedRoot.Index);
        await Assert.That(sourceRoot == editedRoot).IsFalse();
    }

    [Test]
    public async Task ALoadedTree_OwnsAFrozenNameTable_SoANewNameCannotBeInterned(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = XmlDocumentLoader.Load(Sample.AsSpan());

        var status = source.Names.TryIntern("brand-new-name", out _);

        await Assert.That(source.Names.IsFrozen).IsTrue();
        await Assert.That(status).IsEqualTo(XmlNameTableStatus.Frozen);
    }

    [Test]
    public async Task TheRewrite_SharesTheNameTableOfTheSource(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = XmlDocumentLoader.Load(Sample.AsSpan());
        var edited = Rewrite(source, attribute: "id", replacement: "9");

        await Assert.That(edited.Names).IsSameReferenceAs(source.Names);
    }

    private static XmlDocumentTree Rewrite(
        XmlDocumentTree source,
        string? attribute = null,
        string? replacement = null,
        string? dropElement = null
    )
    {
        using var builder = new XmlTreeBuilder(source.Names);
        XmlTreePump.Pump(source.Document, new RewritingSink(builder, attribute, replacement, dropElement));
        return builder.Complete();
    }
}
