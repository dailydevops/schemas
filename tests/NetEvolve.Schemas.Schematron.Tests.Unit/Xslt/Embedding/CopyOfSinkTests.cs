namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Embedding;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The sink that the <see langword="select"/> of an <c>xsl:copy-of</c> in a property evaluates into.</summary>
public class CopyOfSinkTests
{
    [Test]
    public async Task Item_OfANode_AddsItsStringValueToTheTextAndTheNodeToTheContent()
    {
        using var text = new TextSink(100);
        using var content = new EmbeddedContent().BeginFindingContent();
        var sink = new CopyOfSink();
        sink.Begin(text, content);

        sink.Item(XdmItem.FromNode(AssertionTree.Node("order1")));

        await Assert.That(text.ToString()).IsEqualTo("txt12");
        await Assert.That(content.TryComplete(out _, out _)).IsTrue();
    }

    [Test]
    public async Task Item_OfAnAtomicValue_AddsItToBothAndSeparatesTheNextOneByASpace()
    {
        using var text = new TextSink(100);
        using var content = new EmbeddedContent().BeginFindingContent();
        var sink = new CopyOfSink();
        sink.Begin(text, content);

        sink.Item(XdmItem.FromString("a"));
        sink.Item(XdmItem.FromString("b"));

        await Assert.That(text.ToString()).IsEqualTo("a b");
    }

    [Test]
    public async Task Item_OfAValueWithoutATextForm_AddsNothingToTheContent()
    {
        using var text = new TextSink(100);
        using var content = new EmbeddedContent().BeginFindingContent();
        var sink = new CopyOfSink();
        sink.Begin(text, content);

        sink.Item(default(XdmItem));

        await Assert.That(text.ToString()).IsEqualTo(string.Empty);
        await Assert.That(text.Failure).IsNotNull();
    }

    [Test]
    public async Task Text_GoesToBoth()
    {
        using var text = new TextSink(100);
        using var content = new EmbeddedContent().BeginFindingContent();
        var sink = new CopyOfSink();
        sink.Begin(text, content);

        sink.Text("plain".AsSpan());

        await Assert.That(text.ToString()).IsEqualTo("plain");
        await Assert.That(sink.Kind).IsEqualTo(SequenceSinkKind.Items);
    }

    [Test]
    public async Task Content_IsAProgrammingError()
    {
        var sink = new CopyOfSink();

        await Assert.That(() => sink.Content).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task BeginFragment_AndEndFragment_BuildAParentlessNodeThroughTheContent()
    {
        using var text = new TextSink(100);
        using var content = new EmbeddedContent().BeginFindingContent();
        var sink = new CopyOfSink();
        sink.Begin(text, content);

        var tree = sink.BeginFragment();
        var name = tree.Names.Intern(string.Empty, "e", string.Empty);
        tree.StartElement(name, default);
        tree.EndAttributes();
        tree.EndElement(name);
        var node = sink.EndFragment(tree);

        await Assert.That(node.IsNode).IsTrue();
    }

    [Test]
    public async Task Begin_NullArguments_Throw()
    {
        var sink = new CopyOfSink();
        using var text = new TextSink(10);
        using var content = new EmbeddedContent().BeginFindingContent();

        await Assert.That(() => sink.Begin(null!, content)).Throws<ArgumentNullException>();
        await Assert.That(() => sink.Begin(text, null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task BeginTree_AndEndTree_BuildATemporaryTreeThroughTheContent()
    {
        using var text = new TextSink(100);
        using var content = new EmbeddedContent().BeginFindingContent();
        var sink = new CopyOfSink();
        sink.Begin(text, content);

        var tree = sink.BeginTree();
        var document = sink.EndTree(tree);

        await Assert.That(document.IsNode).IsTrue();
    }

    [Test]
    public async Task TreeMembers_BeforeBegin_AreAProgrammingError()
    {
        var sink = new CopyOfSink();
        using var content = new EmbeddedContent().BeginFindingContent();

        await Assert.That(() => sink.BeginTree()).Throws<InvalidOperationException>();
        await Assert.That(() => sink.BeginFragment()).Throws<InvalidOperationException>();
        await Assert.That(() => sink.EndTree(content.BeginTree())).Throws<InvalidOperationException>();
        await Assert.That(() => sink.EndFragment(content.BeginFragment())).Throws<InvalidOperationException>();
    }
}
