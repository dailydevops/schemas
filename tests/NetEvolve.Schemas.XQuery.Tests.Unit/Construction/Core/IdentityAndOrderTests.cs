namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XQuery.Construction.Core;
using static ConstructionTestSupport;

public class IdentityAndOrderTests
{
    [Test]
    public async Task CopyNode_ProducesNodesThatAreNotIdenticalToTheirSource()
    {
        var source = SourceTree();
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.CopyNode(source.Child(0));
        sink.EndElement();

        var copy = sink.Complete().FirstChild;

        await Assert.That(copy == source.Child(0)).IsFalse();
        await Assert.That(ReferenceEquals(copy.Tree, source.Tree)).IsFalse();
        await Assert.That(copy.Child(0).Dump()).IsEqualTo(source.Child(0).Child(0).Dump());
    }

    [Test]
    public async Task TwoNewTrees_OrderByCreation()
    {
        var first = Build("first");
        var second = Build("second");

        await Assert.That(first.CompareDocumentOrder(second)).IsLessThan(0);
        await Assert.That(second.CompareDocumentOrder(first)).IsGreaterThan(0);
        await Assert.That(first.CompareDocumentOrder(first)).IsEqualTo(0);

        static XmlNode Build(string name)
        {
            using var sink = NewSink();
            sink.StartElement(sink.N(name));
            sink.EndElement();
            return sink.Complete();
        }
    }

    [Test]
    public async Task TwoSinksBuiltInReverseOrderOfCompletion_OrderByCompletion()
    {
        using var a = NewSink();
        using var b = NewSink();
        a.StartElement(a.N("a"));
        b.StartElement(b.N("b"));
        a.EndElement();
        b.EndElement();

        var second = b.Complete();
        var first = a.Complete();

        await Assert.That(second.CompareDocumentOrder(first)).IsLessThan(0);
    }

    [Test]
    public async Task Complete_OfASingleTextNode_ReturnsAStandaloneTextNode()
    {
        using var sink = NewSink();
        sink.Text("a");
        sink.Text("b");

        var node = sink.Complete();

        await Assert.That(node.Kind).IsEqualTo(XmlNodeKind.Text);
        await Assert.That(node.StringValue).IsEqualTo("ab");
    }

    [Test]
    public async Task Complete_OfASingleAttribute_ReturnsAStandaloneAttributeNode()
    {
        using var sink = NewSink();
        sink.Attribute(sink.N("x"), "1");

        var node = sink.Complete();

        await Assert.That(node.Kind).IsEqualTo(XmlNodeKind.Attribute);
        await Assert.That(node.StringValue).IsEqualTo("1");
    }

    [Test]
    public async Task SecondTopLevelNode_WithoutADocument_Throws()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.EndElement();

        await Assert.That(() => sink.Comment("c")).Throws<InvalidOperationException>();
    }
}
