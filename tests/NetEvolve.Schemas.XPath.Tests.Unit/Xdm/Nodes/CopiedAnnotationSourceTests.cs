namespace NetEvolve.Schemas.XPath.Tests.Unit.Xdm.Nodes;

using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The annotations that copied nodes keep: a node with a snapshot reads it, every other node reads the inner source.</summary>
public class CopiedAnnotationSourceTests
{
    private static readonly CopiedAnnotationSource Source = new(static () => UntypedAnnotationSource.Instance);

    [Test]
    public async Task Node_WithASingleValueSnapshot_ReadsTheSnapshot()
    {
        var (tree, copy, _) = Tree(
            new CopiedAnnotationMap.Snapshot(
                XdmTypeId.XsInteger,
                XdmSequence.Create(XdmItem.FromInteger(7)),
                true,
                false
            )
        );
        var node = new XPathNode(new XmlNode(tree, copy));

        await Assert.That(Source.GetTypeAnnotation(in node)).IsEqualTo(XdmTypeId.XsInteger);
        await Assert.That(Source.TryGetTypedValue(in node, out var one)).IsTrue();
        await Assert.That(one.Kind).IsEqualTo(XdmItemKind.XsInteger);
        await Assert.That(Source.TryGetTypedValues(in node, out var all)).IsTrue();
        await Assert.That(all.Count).IsEqualTo(1);
        await Assert.That(Source.HasTypedValue(in node)).IsTrue();
        await Assert.That(Source.IsNilled(in node)).IsFalse();
    }

    [Test]
    public async Task Node_WithAListSnapshot_HasNoSingleValue()
    {
        var values = XdmSequence.Create(new[] { XdmItem.FromInteger(1), XdmItem.FromInteger(2) });
        var (tree, copy, _) = Tree(new CopiedAnnotationMap.Snapshot(XdmTypeId.XsInteger, values, true, false));
        var node = new XPathNode(new XmlNode(tree, copy));

        await Assert.That(Source.TryGetTypedValue(in node, out _)).IsFalse();
        await Assert.That(Source.TryGetTypedValues(in node, out var all)).IsTrue();
        await Assert.That(all.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Node_WithANilledSnapshotWithoutValues_IsNilledAndHasNoValue()
    {
        var (tree, copy, _) = Tree(new CopiedAnnotationMap.Snapshot(XdmTypeId.XsString, null, false, true));
        var node = new XPathNode(new XmlNode(tree, copy));

        await Assert.That(Source.IsNilled(in node)).IsTrue();
        await Assert.That(Source.HasTypedValue(in node)).IsFalse();
        await Assert.That(Source.TryGetTypedValue(in node, out _)).IsFalse();
        await Assert.That(Source.TryGetTypedValues(in node, out var all)).IsFalse();
        await Assert.That(all.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Node_WithoutASnapshot_ReadsTheInnerSource()
    {
        var (tree, _, plain) = Tree(new CopiedAnnotationMap.Snapshot(XdmTypeId.XsInteger, null, true, false));
        var node = new XPathNode(new XmlNode(tree, plain));

        await Assert.That(Source.GetTypeAnnotation(in node)).IsEqualTo(node.TypeAnnotation);
        await Assert.That(Source.TryGetTypedValue(in node, out _)).IsFalse();
        await Assert.That(Source.TryGetTypedValues(in node, out _)).IsFalse();
        await Assert.That(Source.HasTypedValue(in node)).IsTrue();
        await Assert.That(Source.IsNilled(in node)).IsFalse();
    }

    [Test]
    public async Task TryGetComplexType_NodeWithASnapshot_HasNoComplexType()
    {
        var (tree, copy, _) = Tree(new CopiedAnnotationMap.Snapshot(XdmTypeId.XsInteger, null, true, false));
        var node = new XPathNode(new XmlNode(tree, copy));
        var source = new CopiedAnnotationSource(static () => new TypeSource());

        await Assert.That(source.TryGetComplexType(in node, out var view)).IsFalse();
        await Assert.That(view).IsNull();
    }

    [Test]
    public async Task TryGetComplexType_InnerWithoutTypeSource_HasNoComplexType()
    {
        var (tree, _, plain) = Tree(new CopiedAnnotationMap.Snapshot(XdmTypeId.XsInteger, null, true, false));
        var node = new XPathNode(new XmlNode(tree, plain));

        await Assert.That(Source.TryGetComplexType(in node, out var view)).IsFalse();
        await Assert.That(view).IsNull();
    }

    [Test]
    public async Task TryGetComplexType_NodeWithoutASnapshot_AsksTheInnerSource()
    {
        var (tree, _, plain) = Tree(new CopiedAnnotationMap.Snapshot(XdmTypeId.XsInteger, null, true, false));
        var node = new XPathNode(new XmlNode(tree, plain));
        var source = new CopiedAnnotationSource(static () => new TypeSource());

        await Assert.That(source.TryGetComplexType(in node, out _)).IsTrue();
    }

    private sealed class TypeSource : IXdmTypeAnnotationSource, IXdmNodeTypeSource
    {
        public bool TryGetComplexType(in XPathNode node, out IXdmComplexTypeView? view)
        {
            view = null;
            return true;
        }

        public XdmTypeId GetTypeAnnotation(in XPathNode node) => XdmTypeId.Untyped;

        public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
        {
            typedValue = default;
            return false;
        }

        public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
        {
            values = XdmSequence.Empty;
            return false;
        }

        public bool HasTypedValue(in XPathNode node) => false;

        public bool IsNilled(in XPathNode node) => false;
    }

    // Registers a snapshot for the element a of a tree and returns the index of that element and of its sibling b, which has none.
    private static (XmlDocumentTree Tree, int Copy, int Plain) Tree(CopiedAnnotationMap.Snapshot snapshot)
    {
        var tree = XmlDocumentLoader.LoadFromMemory(Encoding.UTF8.GetBytes("<r><a/><b/></r>"));
        var root = tree.Document.FirstChild;
        var copy = root.FirstChild.Index;
        var plain = root.FirstChild.NextSibling.Index;
        CopiedAnnotationMap.Record(tree, copy, snapshot);
        return (tree, copy, plain);
    }
}
