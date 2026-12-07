namespace NetEvolve.Schemas.Xml.Tests.Unit.Model.Traversal;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.Xml.Writer;

public class XmlTreePumpTests
{
    private static XmlEventRecord Ev(XmlEventKind kind, XmlName name = default, XmlPosition position = default) =>
        new(kind, name, position);

    private static XmlEventRecord Ns(XmlSymbol prefix, XmlSymbol uri) =>
        new(XmlEventKind.NamespaceDeclaration, Prefix: prefix, Uri: uri);

    private static XmlEventRecord Attr(XmlName name, string value) => new(XmlEventKind.Attribute, name, Text: value);

    private static XmlEventRecord Txt(string text) => new(XmlEventKind.Text, Text: text);

    private static void Replay(IEnumerable<XmlEventRecord> events, XmlTreeBuilder b)
    {
        foreach (var e in events)
        {
            switch (e.Kind)
            {
                case XmlEventKind.StartDocument:
                    b.StartDocument(default);
                    break;
                case XmlEventKind.EndDocument:
                    b.EndDocument();
                    break;
                case XmlEventKind.StartElement:
                    b.StartElement(e.Name, e.Position);
                    break;
                case XmlEventKind.NamespaceDeclaration:
                    b.NamespaceDeclaration(e.Prefix, e.Uri);
                    break;
                case XmlEventKind.Attribute:
                    b.Attribute(e.Name, e.Text);
                    break;
                case XmlEventKind.EndAttributes:
                    b.EndAttributes();
                    break;
                case XmlEventKind.EndElement:
                    b.EndElement(e.Name);
                    break;
                case XmlEventKind.Text:
                    b.Text(e.Text, XmlTextKind.Text);
                    break;
                case XmlEventKind.Comment:
                    b.Comment(e.Text);
                    break;
                case XmlEventKind.ProcessingInstruction:
                    b.ProcessingInstruction(e.Prefix, e.Text);
                    break;
                default:
                    throw new InvalidOperationException(e.Kind.ToString());
            }
        }
    }

    // <a xmlns="urn:d" xmlns:p="urn:p" id="1"><b xmlns:p="urn:q" xmlns="">t</b><!--c--><?pi d?><p:c/></a>
    private static (XmlNameTable Names, List<XmlEventRecord> Script) Sample()
    {
        var n = new SpanInterningNameTable(1000);
        var p = n.Intern("p");
        var d = n.Intern("urn:d");
        var up = n.Intern("urn:p");
        var uq = n.Intern("urn:q");
        var a = n.Intern("", "a", "urn:d");
        var b = n.Intern("", "b", "");
        var c = n.Intern("p", "c", "urn:p");
        var script = new List<XmlEventRecord>
        {
            Ev(XmlEventKind.StartDocument),
            Ev(XmlEventKind.StartElement, a, new XmlPosition(1, 1, 0)),
            Ns(default, d),
            Ns(p, up),
            Attr(n.Intern("", "id", ""), "1"),
            Ev(XmlEventKind.EndAttributes),
            Ev(XmlEventKind.StartElement, b, new XmlPosition(2, 3, 20)),
            Ns(p, uq),
            Ns(default, default),
            Ev(XmlEventKind.EndAttributes),
            Txt("t"),
            Ev(XmlEventKind.EndElement, b),
            new(XmlEventKind.Comment, Text: "c"),
            new(XmlEventKind.ProcessingInstruction, Prefix: n.Intern("pi"), Text: "d"),
            Ev(XmlEventKind.StartElement, c, new XmlPosition(3, 5, 40)),
            Ev(XmlEventKind.EndAttributes),
            Ev(XmlEventKind.EndElement, c),
            Ev(XmlEventKind.EndElement, a),
            Ev(XmlEventKind.EndDocument),
        };
        return (n, script);
    }

    private static XmlDocumentTree Build(XmlNameTable names, IEnumerable<XmlEventRecord> script)
    {
        using var builder = new XmlTreeBuilder(names);
        Replay(script, builder);
        return builder.Complete();
    }

    [Test]
    public async Task Pump_Document_YieldsRecordedEventStream()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(tree.Document, sink);

        await Assert.That(sink.Events.SequenceEqual(script)).IsTrue();
    }

    [Test]
    public async Task Pump_Subtree_StartsWithItsRootAndContainsOnlyDescendants()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var b = tree.Document.FirstChild.FirstChild;
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(b, sink);

        await Assert.That(sink.Events[0].Kind).IsEqualTo(XmlEventKind.StartElement);
        await Assert.That(sink.Events[^1].Kind).IsEqualTo(XmlEventKind.EndElement);
        await Assert.That(sink.Events.Count(e => e.Kind is XmlEventKind.StartElement)).IsEqualTo(1);
        await Assert.That(sink.Events.Any(e => e.Kind is XmlEventKind.StartDocument or XmlEventKind.Comment)).IsFalse();
    }

    [Test]
    public async Task Pump_SubtreeUsingAncestorPrefix_DeclaresItOnItsRoot()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var c = tree.Document.FirstChild.FirstChild.NextSibling.NextSibling.NextSibling;
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(c, sink);

        var declarations = sink.Events.Where(e => e.Kind == XmlEventKind.NamespaceDeclaration).ToArray();
        await Assert.That(declarations.Length).IsEqualTo(2);
        await Assert
            .That(declarations.Any(e => e.Prefix == names.Intern("p") && e.Uri == names.Intern("urn:p")))
            .IsTrue();
    }

    // <a xmlns:p="urn:p"><b><c/></b></a>: b and c declare nothing and share the bindings of a.
    [Test]
    public async Task Pump_ElementsWithoutDeclarations_EmitNoDeclarationsBelowTheRoot()
    {
        var n = new SpanInterningNameTable(1000);
        var a = n.Intern("", "a", "");
        var b = n.Intern("", "b", "");
        var c = n.Intern("", "c", "");
        var script = new List<XmlEventRecord>
        {
            Ev(XmlEventKind.StartDocument),
            Ev(XmlEventKind.StartElement, a, new XmlPosition(1, 1, 0)),
            Ns(n.Intern("p"), n.Intern("urn:p")),
            Ev(XmlEventKind.EndAttributes),
            Ev(XmlEventKind.StartElement, b, new XmlPosition(1, 20, 19)),
            Ev(XmlEventKind.EndAttributes),
            Ev(XmlEventKind.StartElement, c, new XmlPosition(1, 23, 22)),
            Ev(XmlEventKind.EndAttributes),
            Ev(XmlEventKind.EndElement, c),
            Ev(XmlEventKind.EndElement, b),
            Ev(XmlEventKind.EndElement, a),
            Ev(XmlEventKind.EndDocument),
        };
        var tree = Build(n, script);
        var whole = new RecordingXmlSink(n);
        var subtree = new RecordingXmlSink(n);

        XmlTreePump.Pump(tree.Document, whole);
        XmlTreePump.Pump(tree.Document.FirstChild.FirstChild.FirstChild, subtree);

        await Assert.That(whole.Events.SequenceEqual(script)).IsTrue();
        await Assert.That(subtree.Events.Count(e => e.Kind == XmlEventKind.NamespaceDeclaration)).IsEqualTo(1);
    }

    [Test]
    public async Task Pump_IntoSinkWithOtherNameTable_TranslatesSymbols()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var sink = new RecordingXmlSink(new SpanInterningNameTable(1000));

        XmlTreePump.Pump(tree.Document, sink);

        var start = sink.Events.First(e => e.Kind == XmlEventKind.StartElement);
        await Assert.That(sink.Names.GetString(start.Name.Local)).IsEqualTo("a");
        await Assert.That(sink.Names.GetString(start.Name.NamespaceUri)).IsEqualTo("urn:d");
        var pi = sink.Events.First(e => e.Kind == XmlEventKind.ProcessingInstruction);
        await Assert.That(sink.Names.GetString(pi.Prefix)).IsEqualTo("pi");
    }

    [Test]
    public async Task Pump_LeafNodes_EmitTheirSingleEvent()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var a = tree.Document.FirstChild;
        var text = a.FirstChild.FirstChild;
        var comment = a.FirstChild.NextSibling;
        var pi = comment.NextSibling;
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(text, sink);
        XmlTreePump.Pump(comment, sink);
        XmlTreePump.Pump(pi, sink);

        XmlEventKind[] expected = [XmlEventKind.Text, XmlEventKind.Comment, XmlEventKind.ProcessingInstruction];
        await Assert.That(sink.Events.Select(e => e.Kind).SequenceEqual(expected)).IsTrue();
    }

    [Test]
    public async Task Pump_AttributeAndNamespaceRoots_EmitNothing()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var a = tree.Document.FirstChild;
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(a.FirstAttribute, sink);
        XmlTreePump.Pump(a.FirstNamespace, sink);

        await Assert.That(sink.Events.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Pump_NestedRootThatUndeclaresDefaultNamespace_DeclaresOnlyInScopeBindings()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var b = tree.Document.FirstChild.FirstChild;
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(b, sink);

        var declarations = sink.Events.Where(e => e.Kind == XmlEventKind.NamespaceDeclaration).ToArray();
        await Assert.That(declarations.Length).IsEqualTo(1);
        await Assert.That(declarations[0].Prefix).IsEqualTo(names.Intern("p"));
        await Assert.That(declarations[0].Uri).IsEqualTo(names.Intern("urn:q"));
    }

    [Test]
    [Arguments("", "<a xmlns=\"urn:d\"><b xmlns=\"\"/></a>")]
    [Arguments("p", "<p:a xmlns:p=\"urn:d\"><b/></p:a>")]
    public async Task Pump_ChildThatDoesNotInheritNamespaces_IsWrittenByTheXmlWriter(string prefix, string expected)
    {
        var names = new SpanInterningNameTable(1000);
        var parent = names.Intern(prefix, "a", "urn:d");
        var child = names.Intern("", "b", "");
        using var builder = new XmlTreeBuilder(names);
        builder.StartElement(parent, default);
        builder.NamespaceDeclaration(names.Intern(prefix), names.Intern("urn:d"));
        builder.StartElement(child, default, inheritNamespaces: false);
        builder.EndElement(child);
        builder.EndElement(parent);
        var tree = builder.Complete();
        var buffer = new ArrayBufferWriter<char>();
        using var writer = new XmlWriter(buffer, names, new XmlWriterOptions());

        XmlTreePump.Pump(tree.Document, writer);

        await Assert.That(buffer.WrittenSpan.ToString()).IsEqualTo(expected);
    }

    [Test]
    public async Task Pump_IntoStructSink_AllocatesNothingPerNode()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var sink = new CountingStructSink(names);
        var root = tree.Document;

        AllocationAssert.NoAllocation(() => XmlTreePump.Pump(root, ref sink));

        await Assert.That(sink.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Pump_TreeOfDepth100000_DoesNotOverflowTheStack()
    {
        const int Depth = 100_000;
        var names = new SpanInterningNameTable(1000);
        var name = names.Intern("", "e", "");
        using var builder = new XmlTreeBuilder(names);
        for (var i = 0; i < Depth; i++)
        {
            builder.StartElement(name, default);
        }

        for (var i = 0; i < Depth; i++)
        {
            builder.EndElement(name);
        }

        var tree = builder.Complete();
        var sink = new CountingStructSink(names);

        XmlTreePump.Pump(tree.Document, ref sink);

        // StartElement, EndAttributes and EndElement per element.
        await Assert.That(sink.Count).IsEqualTo(Depth * 3);
    }

    [Test]
    public async Task Pump_DefaultNode_ThrowsArgumentNullException()
    {
        var sink = new RecordingXmlSink(new SpanInterningNameTable(16));

        var ex = await Assert.That(() => XmlTreePump.Pump(default, sink)).Throws<ArgumentNullException>();

        await Assert.That(ex!.ParamName).IsEqualTo("node");
    }

    [Test]
    public async Task Pump_DefaultNodeWithStructSink_ThrowsArgumentNullException()
    {
        var sink = new CountingStructSink(new SpanInterningNameTable(16));

        await Assert.That(() => XmlTreePump.Pump(default, ref sink)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Pump_NullSink_ThrowsArgumentNullException()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);

        var ex = await Assert.That(() => XmlTreePump.Pump(tree.Document, null!)).Throws<ArgumentNullException>();

        await Assert.That(ex!.ParamName).IsEqualTo("sink");
    }

    [Test]
    public async Task Pump_NullClassSinkByReference_ThrowsArgumentNullException()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        RecordingXmlSink sink = null!;

        await Assert.That(() => XmlTreePump.Pump(tree.Document, ref sink)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Pump_Document_PassesTheRecordedPositionOfEveryElement()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(tree.Document, sink);

        var expected = new List<XmlPosition>();
        for (var row = 0; row < tree.Count; row++)
        {
            if (tree.GetKind(row) == XmlNodeKind.Element)
            {
                expected.Add(tree.GetPosition(row));
            }
        }

        var actual = sink.Events.Where(e => e.Kind == XmlEventKind.StartElement).Select(e => e.Position).ToList();
        await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        await Assert.That(actual[1]).IsEqualTo(new XmlPosition(2, 3, 20));
    }

    [Test]
    public async Task Pump_Subtree_PassesThePositionOfALaterElement()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var last = Enumerable.Range(0, tree.Count).Last(r => tree.GetKind(r) == XmlNodeKind.Element);
        var c = new XmlNode(tree, last);
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(c, sink);

        await Assert.That(sink.Events[0].Position).IsEqualTo(new XmlPosition(3, 5, 40));
    }

    [Test]
    public async Task Pump_TreeWithoutPositions_PassesDefaultPositions()
    {
        var (names, script) = Sample();
        using var builder = new XmlTreeBuilder(names, trackPositions: false);
        Replay(script, builder);
        var tree = builder.Complete();
        var sink = new RecordingXmlSink(names);

        XmlTreePump.Pump(tree.Document, sink);

        await Assert
            .That(sink.Events.Where(e => e.Kind == XmlEventKind.StartElement).All(e => e.Position == default))
            .IsTrue();
    }

    [Test]
    public async Task GetPositionForward_AdvancesTheSlotAndMatchesGetPosition()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var slot = -1;

        for (var row = 0; row < tree.Count; row++)
        {
            if (tree.GetKind(row) == XmlNodeKind.Element)
            {
                await Assert.That(tree.GetPositionForward(row, ref slot)).IsEqualTo(tree.GetPosition(row));
            }
        }
    }

    [Test]
    public async Task GetPositionForward_NonElementRow_ReturnsDefault()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var slot = -1;

        await Assert.That(tree.GetPositionForward(0, ref slot)).IsEqualTo(default(XmlPosition));
    }

    [Test]
    public async Task Pump_ClassOverloadWithWriter_ProducesSameBytesAsGenericOverload()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var options = new XmlWriterOptions(omitXmlDeclaration: true);
        var direct = new ArrayBufferWriter<byte>();
        var generic = new ArrayBufferWriter<byte>();

        using (var writer = new XmlWriter(direct, names, options))
        {
            XmlTreePump.Pump(tree.Document, (IXmlSink)writer);
        }

        using (var writer = new XmlWriter(generic, names, options))
        {
            var sink = writer;
            XmlTreePump.Pump(tree.Document, ref sink);
        }

        await Assert.That(direct.WrittenCount).IsGreaterThan(0);
        await Assert.That(direct.WrittenSpan.SequenceEqual(generic.WrittenSpan)).IsTrue();
    }

    [Test]
    public async Task Pump_ClassOverloadWithBuilder_ProducesSameTreeAsGenericOverload()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        using var direct = new XmlTreeBuilder(names);
        using var generic = new XmlTreeBuilder(names);
        var genericSink = generic;

        XmlTreePump.Pump(tree.Document, (IXmlSink)direct);
        XmlTreePump.Pump(tree.Document, ref genericSink);

        var directEvents = new RecordingXmlSink(names);
        var genericEvents = new RecordingXmlSink(names);
        XmlTreePump.Pump(direct.Complete().Document, directEvents);
        XmlTreePump.Pump(generic.Complete().Document, genericEvents);

        await Assert.That(directEvents.Events.SequenceEqual(script)).IsTrue();
        await Assert.That(directEvents.Events.SequenceEqual(genericEvents.Events)).IsTrue();
    }

    [Test]
    public async Task Pump_ClassOverloadWithRecordingSink_ProducesSameEventsAsGenericOverload()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);
        var direct = new RecordingXmlSink(names);
        var generic = new RecordingXmlSink(names);

        XmlTreePump.Pump(tree.Document, (IXmlSink)direct);
        XmlTreePump.Pump(tree.Document, ref generic);

        await Assert.That(direct.Events.SequenceEqual(script)).IsTrue();
        await Assert.That(direct.Events.SequenceEqual(generic.Events)).IsTrue();
    }

    [Test]
    public async Task Pump_ClassOverloadWithNullSink_ThrowsArgumentNullException()
    {
        var (names, script) = Sample();
        var tree = Build(names, script);

        var ex = await Assert
            .That(() => XmlTreePump.Pump(tree.Document, (IXmlSink)null!))
            .Throws<ArgumentNullException>();

        await Assert.That(ex!.ParamName).IsEqualTo("sink");
    }
}
