namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Construction.Core;
using static ConstructionTestSupport;

public class CoverageGapTests
{
    [Test]
    public async Task Item_WithANode_CopiesIt()
    {
        var source = SourceTree();
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Item(XdmItem.FromNode(new XPathNode(source.Child(0).Child(0))));
        sink.Item(XdmItem.FromBoolean(true));
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a><p:c p:a=\"1\">[t]</p:c>[true]</a>");
    }

    [Test]
    public async Task Atomic_WithAValueThatNeedsACast_UsesItsStringForm()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Atomic(XdmItem.FromDouble(1.5));
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a>[1.5]</a>");
    }

    [Test]
    public async Task CopyNode_OfTextCommentAndProcessingInstruction_AddsThem()
    {
        using var builder = new XmlTreeBuilder(new NetEvolve.Schemas.Xml.Text.NameTable.SpanInterningNameTable(1000));
        var r = builder.Names.Intern("", "r", "");
        builder.StartElement(r, default);
        builder.EndAttributes();
        builder.Text("t".AsSpan(), XmlTextKind.Text);
        builder.Comment("c".AsSpan());
        builder.ProcessingInstruction(builder.Names.Intern("pi".AsSpan()), "d".AsSpan());
        builder.EndElement(r);
        var source = new XmlNode(builder.Complete(), 0);

        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        for (var c = source.FirstChild; !c.IsEmpty; c = c.NextSibling)
        {
            sink.CopyNode(c);
        }

        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a>[t]<!--c--><?pi d?></a>");
    }

    [Test]
    public async Task CopyNode_OfANamespaceNode_DeclaresItOnTheOpenElement()
    {
        var source = SourceTree().Child(0);
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.CopyNode(source.FirstNamespace);
        sink.EndElement();

        await Assert.That(sink.Complete().InScope().Length).IsGreaterThan(0);
    }

    [Test]
    public async Task CopyNode_OfANamespaceNodeAfterContent_RaisesXqty0024()
    {
        var source = SourceTree().Child(0);
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Text("t");

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.CopyNode(source.FirstNamespace));

        await Assert.That(ex.Code).IsEqualTo("XQTY0024");
    }

    [Test]
    public async Task CopyNode_OfANamespaceNodeAtTopLevel_RaisesXpty0004()
    {
        var source = SourceTree().Child(0);
        using var sink = NewSink();

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.CopyNode(source.FirstNamespace));

        await Assert.That(ex.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task CopyNode_OfAnAttributeIntoADocument_RaisesXpty0004()
    {
        var attribute = SourceTree().Child(0).Child(0).FirstAttribute;
        using var sink = NewSink();
        sink.StartDocument();

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.CopyNode(attribute));

        await Assert.That(ex.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task CopyNode_WithTheNameTableOfTheSink_KeepsTheSymbols()
    {
        var table = new NetEvolve.Schemas.Xml.Text.NameTable.SpanInterningNameTable(1000);
        using var builder = new XmlTreeBuilder(table);
        var r = builder.Names.Intern("", "r", "");
        builder.StartElement(r, default);
        builder.Attribute(builder.Names.Intern("", "x", ""), "1".AsSpan());
        builder.EndAttributes();
        builder.EndElement(r);
        var source = new XmlNode(builder.Complete(), 0);

        using var sink = new XQueryConstructionSink(table, XQueryConstructionOptions.Default);
        sink.CopyNode(source);

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<r x=\"1\"></r>");
    }

    [Test]
    public async Task CopyNode_OfNestedElementsWithNoPreserve_CopiesTheWholeSubtree()
    {
        var source = SourceTree();
        using var sink = NewSink(preserve: false);
        sink.CopyNode(source);

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<r><p:c p:a=\"1\">[t]</p:c></r>");
    }

    [Test]
    public async Task StandaloneComment_BuildsACommentNode()
    {
        using var sink = NewSink();
        sink.Comment("c");

        await Assert.That(sink.Complete().Kind).IsEqualTo(XmlNodeKind.Comment);
    }

    [Test]
    public async Task StandaloneProcessingInstruction_BuildsAProcessingInstructionNode()
    {
        using var sink = NewSink();
        sink.ProcessingInstruction("pi", "d");

        await Assert.That(sink.Complete().Kind).IsEqualTo(XmlNodeKind.ProcessingInstruction);
    }

    [Test]
    public async Task SecondStandaloneAttribute_Throws()
    {
        using var sink = NewSink();
        sink.Attribute(sink.N("x"), "1");

        await Assert.That(() => sink.Attribute(sink.N("y"), "2")).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ElementAfterAStandaloneText_Throws()
    {
        using var sink = NewSink();
        sink.Text("t");

        await Assert.That(() => sink.StartElement(sink.N("a"))).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task StartDocument_AfterOtherContent_Throws()
    {
        using var sink = NewSink();
        sink.Comment("c");

        await Assert.That(() => sink.StartDocument()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task EndDocument_WithAnOpenElement_Throws()
    {
        using var sink = NewSink();
        sink.StartDocument();
        sink.StartElement(sink.N("a"));

        await Assert.That(() => sink.EndDocument()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task EndElement_WithoutAnElement_Throws()
    {
        using var sink = NewSink();

        await Assert.That(() => sink.EndElement()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Complete_WithoutAnyNode_Throws()
    {
        using var sink = NewSink();

        await Assert.That(() => sink.Complete()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Complete_Twice_Throws()
    {
        using var sink = NewSink();
        sink.Comment("c");
        _ = sink.Complete();

        await Assert.That(() => sink.Complete()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Element_WithTheXmlPrefixBoundToAnotherNamespace_RaisesXqdy0096()
    {
        using var sink = NewSink();

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.StartElement(sink.N("a", "xml", "urn:other")));

        await Assert.That(ex.Code).IsEqualTo("XQDY0096");
    }

    [Test]
    public async Task Attribute_WithTheXmlPrefix_NeedsNoDeclaration()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Attribute(sink.N("lang", "xml", "http://www.w3.org/XML/1998/namespace"), "en");
        sink.EndElement();

        var element = sink.Complete();

        await Assert.That(element.InScope()).IsEmpty();
        await Assert.That(element.FirstAttribute.StringValue).IsEqualTo("en");
    }

    [Test]
    public async Task Attribute_WithAPrefixThatTheElementAlreadyBindsToTheSameNamespace_DeclaresNothingNew()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a", "p", "urn:p"));
        sink.Attribute(sink.N("x", "p", "urn:p"), "1");
        sink.EndElement();

        await Assert.That(sink.Complete().InScope()).IsEquivalentTo(["p=urn:p"]);
    }

    [Test]
    public async Task Attribute_WithADefaultPrefixAndANamespaceBoundElsewhere_ReusesThatPrefix()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a", "q", "urn:x"));
        sink.Attribute(sink.N("y", "", "urn:x"), "1");
        sink.EndElement();

        var element = sink.Complete();

        await Assert.That(element.FirstAttribute.Name.Prefix == element.Name.Prefix).IsTrue();
        await Assert.That(element.InScope()).IsEquivalentTo(["q=urn:x"]);
    }

    [Test]
    public async Task Dispose_WithoutComplete_IsSafe()
    {
        var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Dispose();

        await Assert.That(() => sink.Complete()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Options_Default_PreservesAndInherits()
    {
        var options = XQueryConstructionOptions.Default;

        await Assert.That(options.PreserveNamespaces).IsTrue();
        await Assert.That(options.InheritNamespaces).IsTrue();
    }
}
