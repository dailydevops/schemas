namespace NetEvolve.Schemas.Xml.Tests.Unit.Interop;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Interop;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;
using XmlDeclaration = NetEvolve.Schemas.Xml.Contracts.XmlDeclaration;
using XmlNameTable = NetEvolve.Schemas.Xml.Contracts.XmlNameTable;
using XmlNode = NetEvolve.Schemas.Xml.Contracts.XmlNode;

public class DtdNodesTests
{
    private const string Source =
        "<!DOCTYPE a PUBLIC \"-//P//E\" \"a.dtd\"[<!ENTITY e \"x\"><!ENTITY n \"\">]><a>1&e;2&n;3</a>";

    private static readonly XmlInteropOptions Preserve = new(allowDocumentType: true, preserveDtdNodes: true);
    private static readonly XmlInteropOptions Plain = new(allowDocumentType: true);

    private static XmlDocument LoadDom(string xml)
    {
        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null! };
        document.LoadXml(xml);
        return document;
    }

    private static string Interchange(XmlNode node)
    {
        var sb = new StringBuilder();
        Walk(sb, node, interchange: true);
        return sb.ToString();
    }

    private static string Visible(XmlNode node)
    {
        var sb = new StringBuilder();
        Walk(sb, node, interchange: false);
        return sb.ToString();
    }

    private static void Walk(StringBuilder sb, XmlNode node, bool interchange)
    {
        var tree = node.Tree!;
        var label = node.Kind switch
        {
            XmlNodeKind.Document => "D",
            XmlNodeKind.Element => "<" + tree.Names.GetString(node.Name.Local) + ">",
            XmlNodeKind.Text => "'" + node.StringValue + "'",
            XmlNodeKind.DocumentType => "!" + tree.Names.GetString(node.Name.Local),
            XmlNodeKind.EntityReference => "&" + tree.Names.GetString(node.Name.Local),
            _ => "?",
        };
        _ = sb.Append(label);
        var first = interchange ? node.FirstInterchangeChild : node.FirstChild;
        if (first.IsEmpty)
        {
            return;
        }

        _ = sb.Append('(');
        for (var child = first; !child.IsEmpty; child = interchange ? child.NextInterchangeSibling : child.NextSibling)
        {
            Walk(sb, child, interchange);
        }

        _ = sb.Append(')');
    }

    [Test]
    public async Task FromXmlDocument_WithOption_KeepsDocumentTypeAndEntityReferencesOutOfTheVisibleTree()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);

        await Assert.That(Interchange(tree.Document)).IsEqualTo("D(!a<a>('1'&e('x')'2'&n'3'))");
        await Assert.That(Visible(tree.Document)).IsEqualTo("D(<a>('1''x''2''3'))");
        await Assert.That(tree.Document.FirstChild.Kind).IsEqualTo(XmlNodeKind.Element);
        await Assert.That(tree.Document.FirstChild.StringValue).IsEqualTo("1x23");
    }

    [Test]
    public async Task FromXmlDocument_DocumentTypeNode_ExposesNameIdentifiersAndInternalSubset()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);

        var doctype = tree.Document.FirstInterchangeChild;

        await Assert.That(doctype.Kind).IsEqualTo(XmlNodeKind.DocumentType);
        await Assert.That(tree.Names.GetString(doctype.Name.Local)).IsEqualTo("a");
        await Assert.That(doctype.PublicId).IsEqualTo("-//P//E");
        await Assert.That(doctype.SystemId).IsEqualTo("a.dtd");
        await Assert.That(doctype.StringValue).IsEqualTo("<!ENTITY e \"x\"><!ENTITY n \"\">");
        await Assert.That(doctype.InterchangeParent).IsEqualTo(tree.Document);
        await Assert.That(doctype.Parent).IsEqualTo(tree.Document);
    }

    [Test]
    public async Task FromXmlDocument_EntityReferenceNode_HasExpansionAsInterchangeChildren()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);

        var root = tree.Document.FirstChild;
        var marker = root.FirstInterchangeChild.NextInterchangeSibling;
        var expansion = marker.FirstInterchangeChild;

        await Assert.That(marker.Kind).IsEqualTo(XmlNodeKind.EntityReference);
        await Assert.That(marker.StringValue).IsEqualTo(string.Empty);
        await Assert.That(expansion.StringValue).IsEqualTo("x");
        await Assert.That(expansion.InterchangeParent).IsEqualTo(marker);
        await Assert.That(expansion.Parent).IsEqualTo(root);
        await Assert.That(expansion.NextSibling.StringValue).IsEqualTo("2");
        await Assert.That(expansion.NextInterchangeSibling.IsEmpty).IsTrue();
    }

    [Test]
    public async Task FromXmlDocument_WithoutOption_DropsBothKindsAsBefore()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Plain);

        await Assert.That(Interchange(tree.Document)).IsEqualTo("D(<a>('1x23'))");
        await Assert.That(((XmlDocumentTree)tree).Count).IsEqualTo(3);
    }

    [Test]
    public async Task FromXmlReader_WithOption_KeepsDocumentType()
    {
        using var xml = XmlReader.Create(
            new StringReader(Source),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null! }
        );

        var tree = XmlInterop.FromXmlReader(xml, Preserve);

        await Assert.That(Interchange(tree.Document)).IsEqualTo("D(!a<a>('1x23'))");
        await Assert.That(tree.Document.FirstInterchangeChild.SystemId).IsEqualTo("a.dtd");
    }

    [Test]
    public async Task FromXDocument_WithOption_KeepsDocumentTypeWithoutIdentifiers()
    {
        var document = XDocument.Parse("<!DOCTYPE a [<!ENTITY e \"x\">]><a>1&e;2</a>");

        var tree = XmlInterop.FromXDocument(document, Preserve);

        var doctype = tree.Document.FirstInterchangeChild;
        await Assert.That(Interchange(tree.Document)).IsEqualTo("D(!a<a>('1x2'))");
        await Assert.That(doctype.PublicId).IsNull();
        await Assert.That(doctype.SystemId).IsNull();
        await Assert.That(doctype.StringValue).IsEqualTo("<!ENTITY e \"x\">");
    }

    [Test]
    public async Task ToXmlDocument_RoundTrip_RestoresDocumentTypeAndEntityReferences()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);

        var copy = XmlInterop.ToXmlDocument(tree.Document);

        var type = (XmlDocumentType)copy.DocumentType!;
        await Assert.That(type.Name).IsEqualTo("a");
        await Assert.That(type.PublicId).IsEqualTo("-//P//E");
        await Assert.That(type.SystemId).IsEqualTo("a.dtd");
        await Assert.That(type.InternalSubset).IsEqualTo("<!ENTITY e \"x\"><!ENTITY n \"\">");
        var root = copy.DocumentElement!;
        await Assert.That(root.ChildNodes[1]!.NodeType).IsEqualTo(XmlNodeType.EntityReference);
        await Assert.That(root.ChildNodes[1]!.Name).IsEqualTo("e");
        await Assert.That(root.ChildNodes[3]!.NodeType).IsEqualTo(XmlNodeType.EntityReference);
        await Assert.That(root.InnerText).IsEqualTo("1x23");
    }

    [Test]
    public async Task ToXDocument_RoundTrip_KeepsDocumentTypeAndExpandedContent()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);

        var copy = XmlInterop.ToXDocument(tree.Document);

        await Assert.That(copy.DocumentType!.Name).IsEqualTo("a");
        await Assert.That(copy.DocumentType.SystemId).IsEqualTo("a.dtd");
        await Assert.That(copy.DocumentType.InternalSubset).IsEqualTo("<!ENTITY e \"x\"><!ENTITY n \"\">");
        await Assert.That(copy.Root!.Value).IsEqualTo("1x23");
    }

    [Test]
    public async Task XmlWriterSink_Pump_WritesDocumentTypeAndEntityReferencesOnce()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);
        var output = new StringBuilder();
        using (var writer = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true }))
        {
            XmlTreePump.Pump(tree.Document, new XmlWriterSink(writer, tree.Names));
        }

        await Assert
            .That(output.ToString())
            .IsEqualTo("<!DOCTYPE a PUBLIC \"-//P//E\" \"a.dtd\"[<!ENTITY e \"x\"><!ENTITY n \"\">]><a>1&e;2&n;3</a>");
    }

    [Test]
    public async Task Pump_ToSinkWithoutEntityReferenceEvents_DeliversExpansionAsContent()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);
        var sink = new RecordingSink(tree.Names);

        XmlTreePump.Pump(tree.Document, sink);

        await Assert.That(string.Join(",", sink.Events)).IsEqualTo("doc,doctype:a,start,t:1,t:x,t:2,t:3,end,enddoc");
    }

    [Test]
    public async Task Pump_ToEntitySink_WrapsTheExpansionInStartAndEndEvents()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);
        var sink = new RecordingEntitySink(tree.Names);

        XmlTreePump.Pump(tree.Document, sink);

        await Assert
            .That(string.Join(",", sink.Events))
            .IsEqualTo("doc,doctype:a,start,t:1,ref:e,t:x,endref:e,t:2,ref:n,endref:n,t:3,end,enddoc");
    }

    [Test]
    public async Task Pump_OfAnEntityReferenceNode_PumpsMarkerAndExpansion()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);
        var marker = tree.Document.FirstChild.FirstInterchangeChild.NextInterchangeSibling;
        var sink = new RecordingEntitySink(tree.Names);

        XmlTreePump.Pump(marker, sink);

        await Assert.That(string.Join(",", sink.Events)).IsEqualTo("ref:e,t:x,endref:e");
    }

    [Test]
    public async Task Pump_OfADocumentTypeNode_PumpsTheDoctypeEvent()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);
        var sink = new RecordingSink(tree.Names);

        XmlTreePump.Pump(tree.Document.FirstInterchangeChild, sink);

        await Assert.That(string.Join(",", sink.Events)).IsEqualTo("doctype:a");
    }

    [Test]
    public async Task Builder_WithOption_BuildsNodesFromEvents_AndNestedReferencesFlatten()
    {
        using var builder = new XmlTreeBuilder { PreserveDtdNodes = true };
        var names = builder.Names;
        var a = names.Intern(string.Empty, "a", string.Empty);
        var b = names.Intern(string.Empty, "b", string.Empty);
        var outer = names.Intern("outer");
        var inner = names.Intern("inner");
        builder.StartDocument(default);
        builder.Doctype(new XmlDoctypeInfo("a".AsSpan(), default, default, default));
        builder.StartElement(a, default);
        builder.EndAttributes();
        builder.Text("1".AsSpan(), XmlTextKind.Text);
        builder.StartEntityReference(outer);
        builder.StartEntityReference(inner);
        builder.StartElement(b, default);
        builder.EndAttributes();
        builder.EndElement(b);
        builder.EndEntityReference(inner);
        builder.StartElement(b, default);
        builder.EndAttributes();
        builder.EndElement(b);
        builder.EndEntityReference(outer);
        builder.Text("2".AsSpan(), XmlTextKind.Text);
        builder.EndElement(a);
        builder.EndDocument();

        var tree = builder.Complete();

        await Assert.That(Interchange(tree.Document)).IsEqualTo("D(!a<a>('1'&outer(&inner(<b>)<b>)'2'))");
        await Assert.That(Visible(tree.Document)).IsEqualTo("D(<a>('1'<b><b>'2'))");
        var first = tree.Document.FirstChild.FirstChild.NextSibling;
        await Assert.That(first.Parent).IsEqualTo(tree.Document.FirstChild);
        await Assert.That(first.NextSibling.NextSibling.StringValue).IsEqualTo("2");
    }

    [Test]
    public async Task Builder_WithoutOption_IgnoresDoctypeAndTreatsReferencesAsTransparent()
    {
        using var builder = new XmlTreeBuilder();
        var a = builder.Names.Intern(string.Empty, "a", string.Empty);
        builder.StartDocument(default);
        builder.Doctype(new XmlDoctypeInfo("a".AsSpan(), default, default, default));
        builder.StartElement(a, default);
        builder.EndAttributes();
        builder.StartEntityReference(builder.Names.Intern("e"));
        builder.Text("x".AsSpan(), XmlTextKind.Text);
        builder.EndEntityReference(builder.Names.Intern("e"));
        builder.EndElement(a);
        builder.EndDocument();

        var tree = builder.Complete();

        await Assert.That(Interchange(tree.Document)).IsEqualTo("D(<a>('x'))");
    }

    [Test]
    public async Task Builder_EndEntityReference_WithoutOpenReference_Throws()
    {
        using var builder = new XmlTreeBuilder { PreserveDtdNodes = true };
        builder.StartDocument(default);

        await Assert
            .That(() => builder.EndEntityReference(builder.Names.Intern("e")))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Builder_Doctype_AfterTheDocumentElementStarted_Throws()
    {
        using var builder = new XmlTreeBuilder { PreserveDtdNodes = true };
        builder.StartDocument(default);
        builder.StartElement(builder.Names.Intern(string.Empty, "a", string.Empty), default);

        await Assert
            .That(() => builder.Doctype(new XmlDoctypeInfo("a".AsSpan(), default, default, default)))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Builder_Complete_WithOpenEntityReference_Throws()
    {
        using var builder = new XmlTreeBuilder { PreserveDtdNodes = true };
        builder.StartDocument(default);
        builder.StartElement(builder.Names.Intern(string.Empty, "a", string.Empty), default);
        builder.EndAttributes();
        builder.StartEntityReference(builder.Names.Intern("e"));

        await Assert.That(() => builder.Complete()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task FromXmlReader_ThatKeepsEntityReferences_KeepsThemAsNodes()
    {
        using var xml = new XmlTextReader(new StringReader(Source))
        {
            DtdProcessing = DtdProcessing.Parse,
            EntityHandling = EntityHandling.ExpandCharEntities,
            XmlResolver = null!,
        };

        var tree = XmlInterop.FromXmlReader(xml, Preserve);

        await Assert.That(Interchange(tree.Document)).IsEqualTo("D(!a<a>('1'&e('x')'2'&n'3'))");
    }

    [Test]
    public async Task Pump_IntoABuilderThatPreserves_CopiesBothKinds()
    {
        var tree = XmlInterop.FromXmlDocument(LoadDom(Source), Preserve);
        using var builder = new XmlTreeBuilder(tree.Names) { PreserveDtdNodes = true };

        XmlTreePump.Pump(tree.Document, builder);
        var copy = builder.Complete();

        await Assert.That(Interchange(copy.Document)).IsEqualTo(Interchange(tree.Document));
        await Assert.That(copy.Document.FirstInterchangeChild.PublicId).IsEqualTo("-//P//E");
    }

    [Test]
    public async Task XmlWriterSink_ReferenceWithElementContent_WritesTheReferenceOnly()
    {
        var document = LoadDom("<!DOCTYPE a [<!ENTITY e \"<b x='1'><!--c--><?p d?>t</b>\">]><a>&e;</a>");
        var tree = XmlInterop.FromXmlDocument(document, Preserve);
        var output = new StringBuilder();
        using (var writer = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true }))
        {
            XmlTreePump.Pump(tree.Document, new XmlWriterSink(writer, tree.Names));
        }

        await Assert.That(output.ToString()).Contains("<a>&e;</a>");
        await Assert.That(output.ToString()).EndsWith("<a>&e;</a>");
    }

    [Test]
    public async Task ToXmlDocument_ReferenceWithElementContent_RestoresTheReference()
    {
        var document = LoadDom("<!DOCTYPE a [<!ENTITY e \"<b x='1'><!--c--><?p d?>t</b>\">]><a>&e;</a>");
        var tree = XmlInterop.FromXmlDocument(document, Preserve);

        var copy = XmlInterop.ToXmlDocument(tree.Document);

        await Assert.That(copy.DocumentElement!.FirstChild!.NodeType).IsEqualTo(XmlNodeType.EntityReference);
        await Assert.That(copy.DocumentElement.InnerText).IsEqualTo("t");
    }

    [Test]
    public async Task Builder_Doctype_Twice_Throws()
    {
        using var builder = new XmlTreeBuilder { PreserveDtdNodes = true };
        builder.StartDocument(default);
        builder.Doctype(new XmlDoctypeInfo("a".AsSpan(), default, default, default));

        await Assert
            .That(() => builder.Doctype(new XmlDoctypeInfo("a".AsSpan(), default, default, default)))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Builder_StartEntityReference_OutsideAnElement_Throws()
    {
        using var builder = new XmlTreeBuilder { PreserveDtdNodes = true };
        builder.StartDocument(default);

        await Assert
            .That(() => builder.StartEntityReference(builder.Names.Intern("e")))
            .Throws<InvalidOperationException>();
    }

    private class RecordingSink(XmlNameTable names) : IXmlSink
    {
        public List<string> Events { get; } = [];

        public XmlNameTable Names { get; } = names;

        public void StartDocument(in XmlDeclaration declaration) => Events.Add("doc");

        public void EndDocument() => Events.Add("enddoc");

        public void StartElement(XmlName name, XmlPosition position) => Events.Add("start");

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

        public void Attribute(XmlName name, ReadOnlySpan<char> value) { }

        public void EndAttributes() { }

        public void EndElement(XmlName name) => Events.Add("end");

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => Events.Add("t:" + text.ToString());

        public void Comment(ReadOnlySpan<char> text) { }

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }

        public void Doctype(in XmlDoctypeInfo doctype) => Events.Add("doctype:" + doctype.Name.ToString());
    }

    private sealed class RecordingEntitySink(XmlNameTable names) : RecordingSink(names), IXmlEntityReferenceSink
    {
        public void StartEntityReference(XmlSymbol name) => Events.Add("ref:" + Names.GetString(name));

        public void EndEntityReference(XmlSymbol name) => Events.Add("endref:" + Names.GetString(name));
    }
}
