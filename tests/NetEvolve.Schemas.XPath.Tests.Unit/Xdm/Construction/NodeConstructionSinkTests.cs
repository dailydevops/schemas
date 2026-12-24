namespace NetEvolve.Schemas.XPath.Tests.Unit.Xdm.Construction;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Xdm.Construction;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The call protocol and the content rules of the construction sink that the node constructors of XPath 4.0 build on.</summary>
public class NodeConstructionSinkTests
{
    private static NodeConstructionSink Create() =>
        new(new SpanInterningNameTable(1_000), NodeConstructionOptions.Default);

    private static XmlName Name(NodeConstructionSink sink, string local, string uri = "", string prefix = "") =>
        sink.Names.Intern(prefix.AsSpan(), local.AsSpan(), uri.AsSpan());

    [Test]
    public async Task Complete_AfterAnElementWithContent_ReturnsTheElement()
    {
        using var sink = Create();
        sink.StartElement(Name(sink, "a"));
        sink.Text("x");
        sink.EndElement();

        var node = sink.Complete();

        await Assert.That(node.Kind).IsEqualTo(XmlNodeKind.Element);
        await Assert.That(node.StringValue).IsEqualTo("x");
    }

    [Test]
    public async Task Text_Standalone_MergesFollowingText()
    {
        using var sink = Create();
        sink.Text("a");
        sink.Text("b");

        var node = sink.Complete();

        await Assert.That(node.Kind).IsEqualTo(XmlNodeKind.Text);
        await Assert.That(node.StringValue).IsEqualTo("ab");
    }

    [Test]
    public async Task NamespaceNode_Standalone_IsTheRoot()
    {
        using var sink = Create();
        sink.NamespaceNode("n", "urn:n");

        var node = sink.Complete();

        await Assert.That(node.Kind).IsEqualTo(XmlNodeKind.Namespace);
        await Assert.That(node.StringValue).IsEqualTo("urn:n");
    }

    [Test]
    public async Task Atomic_SeparatesAdjacentValuesWithASpace()
    {
        using var sink = Create();
        sink.StartDocument();
        sink.Atomic(XdmItem.FromString("a"));
        sink.Atomic(XdmItem.FromInteger(1));
        sink.EndDocument();

        await Assert.That(sink.Complete().StringValue).IsEqualTo("a 1");
    }

    [Test]
    public async Task Atomic_OfAValueWithoutAStringForm_RaisesXPTY0004()
    {
        using var sink = Create();
        sink.StartDocument();

        var failure = Assert.Throws<NodeConstructionException>(() =>
            sink.Atomic(XdmItem.FromFunction(NetEvolve.Schemas.XPath.Xdm.Maps.XdmMap.Empty))
        );

        await Assert.That(failure!.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task StartDocument_Twice_IsRejected()
    {
        using var sink = Create();
        sink.StartDocument();

        await Assert.That(() => sink.StartDocument()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task EndDocument_WithoutADocument_IsRejected()
    {
        using var sink = Create();

        await Assert.That(() => sink.EndDocument()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task EndElement_WithoutAnElement_IsRejected()
    {
        using var sink = Create();

        await Assert.That(() => sink.EndElement()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Complete_WithNothingConstructed_IsRejected()
    {
        using var sink = Create();

        await Assert.That(() => sink.Complete()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Complete_WithAnOpenElement_IsRejected()
    {
        using var sink = Create();
        sink.StartElement(Name(sink, "a"));

        await Assert.That(() => sink.Complete()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Complete_Twice_IsRejected()
    {
        using var sink = Create();
        sink.Text("a");
        _ = sink.Complete();

        await Assert.That(() => sink.Complete()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task SecondTopLevelNode_IsRejected()
    {
        using var sink = Create();
        sink.Comment("a");

        await Assert.That(() => sink.Text("b")).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task SecondTopLevelNamespaceNode_IsRejected()
    {
        using var sink = Create();
        sink.NamespaceNode("a", "urn:a");

        await Assert.That(() => sink.NamespaceNode("b", "urn:b")).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task SecondTopLevelAttribute_IsRejected()
    {
        using var sink = Create();
        sink.Attribute(Name(sink, "a"), "1");

        await Assert.That(() => sink.Attribute(Name(sink, "b"), "2")).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task SecondTopLevelElement_IsRejected()
    {
        using var sink = Create();
        sink.StartElement(Name(sink, "a"));
        sink.EndElement();

        await Assert.That(() => sink.StartElement(Name(sink, "b"))).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Attribute_AfterContent_RaisesXQTY0024()
    {
        using var sink = Create();
        sink.StartElement(Name(sink, "a"));
        sink.Text("x");

        var failure = Assert.Throws<NodeConstructionException>(() => sink.Attribute(Name(sink, "k"), "v"));

        await Assert.That(failure!.Code).IsEqualTo("XQTY0024");
    }

    [Test]
    public async Task Attribute_InADocument_RaisesXPTY0004()
    {
        using var sink = Create();
        sink.StartDocument();

        var failure = Assert.Throws<NodeConstructionException>(() => sink.Attribute(Name(sink, "k"), "v"));

        await Assert.That(failure!.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task CopyNode_OfANamespaceNode_IntoADocument_RaisesXPTY0004()
    {
        var source = BuildNamespaceNode();
        using var sink = Create();
        sink.StartDocument();

        var failure = Assert.Throws<NodeConstructionException>(() => sink.CopyNode(source));

        await Assert.That(failure!.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task CopyNode_OfANamespaceNode_AfterContent_RaisesXQTY0024()
    {
        var source = BuildNamespaceNode();
        using var sink = Create();
        sink.StartElement(Name(sink, "a"));
        sink.Text("x");

        var failure = Assert.Throws<NodeConstructionException>(() => sink.CopyNode(source));

        await Assert.That(failure!.Code).IsEqualTo("XQTY0024");
    }

    [Test]
    public async Task CopyNode_OfADocument_CopiesItsChildren()
    {
        XmlNode source;
        using (var inner = Create())
        {
            inner.StartDocument();
            inner.StartElement(Name(inner, "r"));
            inner.EndElement();
            inner.EndDocument();
            source = inner.Complete();
        }

        using var sink = Create();
        sink.StartElement(Name(sink, "a"));
        sink.CopyNode(source);
        sink.EndElement();

        var node = sink.Complete();

        await Assert.That(node.FirstChild.Kind).IsEqualTo(XmlNodeKind.Element);
    }

    [Test]
    public async Task StartElement_WithAReservedPrefix_RaisesXQDY0096()
    {
        using var sink = Create();

        var failure = Assert.Throws<NodeConstructionException>(() =>
            sink.StartElement(Name(sink, "a", "urn:x", "xmlns"))
        );

        await Assert.That(failure!.Code).IsEqualTo("XQDY0096");
    }

    [Test]
    public async Task NodeLimit_IsReported()
    {
        using var sink = new NodeConstructionSink(
            new SpanInterningNameTable(1_000),
            NodeConstructionOptions.Default,
            null,
            2
        );
        sink.StartElement(Name(sink, "a"));
        sink.StartElement(Name(sink, "b"));
        sink.EndElement();

        var failure = Assert.Throws<NodeConstructionException>(() =>
        {
            sink.StartElement(Name(sink, "c"));
            sink.EndElement();
        });

        await Assert.That(failure!.Code).IsEqualTo(NodeConstructionException.NodeCountExceeded);
    }

    [Test]
    public async Task Dispose_BeforeComplete_ReleasesTheBuilder()
    {
        var sink = Create();
        sink.StartElement(Name(sink, "a"));

        sink.Dispose();
        sink.Dispose();

        await Assert.That(() => sink.Complete()).Throws<InvalidOperationException>();
    }

    private static XmlNode BuildNamespaceNode()
    {
        using var sink = Create();
        sink.NamespaceNode("n", "urn:n");
        return sink.Complete();
    }
}
