namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Construction.Core;
using static ConstructionTestSupport;

public class ContentRuleTests
{
    [Test]
    public async Task Element_WithAdjacentTextCalls_MergesThemIntoOneTextNode()
    {
        using var sink = NewSink();
        var a = sink.N("a");
        sink.StartElement(a);
        sink.Text("one");
        sink.Text("");
        sink.Text("two");
        sink.EndElement();

        var element = sink.Complete();

        await Assert.That(element.Dump()).IsEqualTo("<a>[onetwo]</a>");
        await Assert.That(element.FirstChild.NextSibling.IsEmpty).IsTrue();
    }

    [Test]
    public async Task Element_WithEmptyText_HasNoChild()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Text("");
        sink.EndElement();

        await Assert.That(sink.Complete().FirstChild.IsEmpty).IsTrue();
    }

    [Test]
    public async Task Element_WithAdjacentAtomicValues_SeparatesThemWithOneSpace()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Atomic(XdmItem.FromInteger(1));
        sink.Atomic(XdmItem.FromString("x"));
        sink.Atomic(XdmItem.FromInteger(3));
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a>[1 x 3]</a>");
    }

    [Test]
    public async Task Element_WithTextBetweenAtomicValues_DoesNotSeparateAcrossTheText()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Atomic(XdmItem.FromString("x"));
        sink.Text("-");
        sink.Atomic(XdmItem.FromString("y"));
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a>[x-y]</a>");
    }

    [Test]
    public async Task Element_WithAtomicValuesAroundANode_DoesNotSeparateAcrossTheNode()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Atomic(XdmItem.FromString("x"));
        sink.Comment("c");
        sink.Atomic(XdmItem.FromString("y"));
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a>[x]<!--c-->[y]</a>");
    }

    [Test]
    public async Task Element_WithNestedElementsCommentAndPi_KeepsDocumentOrder()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.StartElement(sink.N("b"));
        sink.Text("t");
        sink.EndElement();
        sink.Comment("c");
        sink.ProcessingInstruction("pi", "d");
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a><b>[t]</b><!--c--><?pi d?></a>");
    }

    [Test]
    public async Task Element_WithAttributes_KeepsThemInOrderBeforeContent()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Attribute(sink.N("x"), "1");
        sink.Attribute(sink.N("y"), "2");
        sink.Text("t");
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a x=\"1\" y=\"2\">[t]</a>");
    }

    [Test]
    public async Task Document_ReplacesDocumentNodeContentByItsChildren()
    {
        var source = SourceTree();
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.CopyNode(source);
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a><r><p:c p:a=\"1\">[t]</p:c></r></a>");
    }

    [Test]
    public async Task Document_ConstructedWithContent_HasTheContentAsChildren()
    {
        using var sink = NewSink();
        sink.StartDocument();
        sink.Comment("c");
        sink.StartElement(sink.N("a"));
        sink.EndElement();
        sink.EndDocument();

        var document = sink.Complete();

        await Assert.That(document.Kind).IsEqualTo(XmlNodeKind.Document);
        await Assert.That(document.Dump()).IsEqualTo("<!--c--><a></a>");
    }

    [Test]
    public async Task Document_WithTextAndAtomicValues_MergesAndSeparates()
    {
        using var sink = NewSink();
        sink.StartDocument();
        sink.Text("a");
        sink.Atomic(XdmItem.FromInteger(1));
        sink.Atomic(XdmItem.FromInteger(2));
        sink.EndDocument();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("[a1 2]");
    }

    [Test]
    public async Task CopyNode_OfASubtree_KeepsTheDescendants()
    {
        var source = SourceTree();
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.CopyNode(source.Child(0));
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a><r><p:c p:a=\"1\">[t]</p:c></r></a>");
    }

    [Test]
    public async Task CopyNode_OfAnAttribute_AddsItToTheElement()
    {
        var source = SourceTree();
        var attribute = source.Child(0).Child(0).FirstAttribute;
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.CopyNode(attribute);
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a p:a=\"1\"></a>");
    }

    [Test]
    public async Task CopyNode_OfAnAttributeAfterContent_RaisesXqty0024()
    {
        var source = SourceTree();
        var attribute = source.Child(0).Child(0).FirstAttribute;
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Text("t");

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.CopyNode(attribute));

        await Assert.That(ex.Code).IsEqualTo("XQTY0024");
    }

    [Test]
    public async Task Elements_AreAnnotatedAsUntypedAndAttributesAsUntypedAtomic()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Attribute(sink.N("x"), "1");
        sink.Text("t");
        sink.EndElement();
        var element = sink.Complete();

        var typedElement = new XPathNode(element);
        var typedAttribute = new XPathNode(element.FirstAttribute);

        await Assert.That(typedElement.TypeAnnotation).IsEqualTo(XdmTypeId.Untyped);
        await Assert.That(typedAttribute.TypeAnnotation).IsEqualTo(XdmTypeId.UntypedAtomic);
    }
}
